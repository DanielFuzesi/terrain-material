namespace DanielFuzesi.Terrain.Material.Samples
{
    using System.Runtime.InteropServices;
    using DanielFuzesi.Terrain.Quadtree;
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>
    /// Draws a fixed square patch with the terrain material. At start it fills the leaves of the patch once with
    /// MaterialPatch.compute (height, normal, temperature, gully mask, sun horizon and three layer weights, in the
    /// quadtree package's leaf layout), binds them to an instance of the material the way the quadtree manager does,
    /// and builds the side walls. Every frame it updates the camera uniforms and makes one indirect draw, or two while an overlay
    /// is set.
    /// </summary>
    public sealed class MaterialPatchDemo : MonoBehaviour
    {
        private const int PlaneSize = 64;   // quads per leaf row in the leaf textures
        private const int ChunkSize = 32;   // quads per leaf row in the grid mesh
        private const int RowLength = 65;   // texels per leaf row
        private const int K = 8;            // tessellation factor scale, as in the game

        private static readonly int CamPosUvId = Shader.PropertyToID("cam_pos_uv");
        private static readonly int RTanHFovId = Shader.PropertyToID("rTan_hFOV");

        [SerializeField] private Material terrainMaterial;
        [SerializeField] private ComputeShader patchCompute;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private Light sun;
        [SerializeField] private MeshFilter sides;
        [Tooltip("Width of the square patch in metres.")]
        [SerializeField] private int patchSize = 512;
        [Tooltip("Leaf level: the patch is split into 4^level leaves.")]
        [SerializeField, Range(0, 3)] private int leafLevel = 2;
        [SerializeField] private float maxTerrainHeight = 240f;
        [Tooltip("How far the terrain shadow march looks towards the sun, in metres.")]
        [SerializeField] private float shadowReach = 400f;
        [Tooltip("Distance the material fades into haze by, in metres.")]
        [SerializeField] private float coveredDistance = 4000f;
        [Tooltip("Depth of the side walls below the lowest edge point, in metres.")]
        [SerializeField] private float baseDepth = 40f;

        private ComputeBuffer keys;
        private ComputeBuffer counters;
        private ComputeBuffer args;
        private TerrainLeafResources leaves;
        private Mesh gridMesh;
        private Mesh sideMesh;
        private Bounds bounds;

        /// <summary>The material instance the patch is drawn with (the asset is never written).</summary>
        public Material MaterialInstance { get; private set; }

        /// <summary>True once the leaves are filled, the material is bound and the walls are built.</summary>
        public bool IsReady { get; private set; }

        /// <summary>Draw the patch with the terrain material. When false only the overlay, if one is set, is drawn.</summary>
        public bool DrawTerrain { get; set; } = true;

        /// <summary>
        /// Optional second material drawn after the terrain material with the same mesh, leaves and camera values, for
        /// example a transparent pass over the patch. Bind it with BindLeaves first. Null: none.
        /// </summary>
        public Material Overlay { get; set; }

        private void Start()
        {
            if (terrainMaterial == null || patchCompute == null)
            {
                Debug.LogError("[MaterialPatchDemo] the terrain material or the patch compute shader is not set.");
                enabled = false;
                return;
            }

            int leafCount = 1 << (2 * leafLevel);
            var keyData = new MortonKeyDecoder.QuadTreeKey[leafCount];
            for (int i = 0; i < leafCount; i++)
                keyData[i] = new MortonKeyDecoder.QuadTreeKey { morton = (uint)i, level = (uint)leafLevel, gen = 0, index = i };
            keys = new ComputeBuffer(leafCount, Marshal.SizeOf<MortonKeyDecoder.QuadTreeKey>());
            keys.SetData(keyData);
            counters = new ComputeBuffer(3, sizeof(uint));
            counters.SetData(new[] { (uint)leafCount, (uint)leafCount, (uint)leafCount });

            float texel = patchSize / (float)(1 << leafLevel) / PlaneSize;
            leaves = TerrainLeafResources.Allocate(leafCount, PlaneSize, patchSize, leafLevel, maxTerrainHeight, texel,
                TerrainLeafChannels.SurfaceMask | TerrainLeafChannels.LayerWeights, TerrainMaterialLayers.LayerCount, counters);

            int kernel = patchCompute.FindKernel("material_patch");
            if (!TerrainLeafLayout.IsGenerationKernel(patchCompute, kernel, out string error))
            {
                Debug.LogError("[MaterialPatchDemo] " + error);
                enabled = false;
                return;
            }
            leaves.BindGenerationInputs(patchCompute, kernel);

            // Terrain shadows need the sun's compass direction; a sun straight overhead casts none.
            Light light = sun != null ? sun : RenderSettings.sun;
            Vector3 toSun = light != null ? -light.transform.forward : Vector3.up;
            var sunXZ = new Vector2(toSun.x, toSun.z);
            bool hasDirection = sunXZ.sqrMagnitude > 1e-6f;
            patchCompute.SetVector("patch_sun_direction_xz", hasDirection ? sunXZ.normalized : Vector2.zero);
            patchCompute.SetFloat("patch_shadow_reach", hasDirection ? shadowReach : 0f);

            new TerrainLeafFrame(keys, null, new Vector2(-0.5f, -0.5f), true).BindPerFrame(patchCompute, kernel);
            int groups = Mathf.CeilToInt(RowLength / 8f);
            patchCompute.Dispatch(kernel, groups, groups, leafCount);

            gridMesh = new Mesh { name = "Material Patch Leaf" };
            GridMeshGenerator.GenerateChunkMeshInstance(ref gridMesh, ChunkSize);
            args = new ComputeBuffer(5, sizeof(uint), ComputeBufferType.IndirectArguments);
            args.SetData(new[] { gridMesh.GetIndexCount(0), (uint)leafCount, gridMesh.GetIndexStart(0), gridMesh.GetBaseVertex(0), 0u });

            MaterialInstance = new Material(terrainMaterial) { name = terrainMaterial.name + " (Patch)" };
            BindLeaves(MaterialInstance);

            bounds = new Bounds(new Vector3(0f, maxTerrainHeight * 0.5f, 0f), new Vector3(patchSize + 2f, maxTerrainHeight + 2f, patchSize + 2f));

            if (sides != null)
            {
                sideMesh = BuildSides(patchSize, texel, baseDepth);
                sides.sharedMesh = sideMesh;
            }
            IsReady = true;
        }

        /// <summary>
        /// Binds the leaf buffers and the patch values to a material, as for the terrain material. Call it once IsReady
        /// is true.
        /// </summary>
        public void BindLeaves(Material material)
        {
            material.SetBuffer("culled_keys", keys);
            material.SetBuffer("biome_weights", leaves.LayerWeights);
            material.SetTexture("_TexArray", leaves.HeightNormal);
            material.SetTexture("_ErosionMaskArray", leaves.SurfaceMask);
            material.SetFloat("maxTerrainHeight", maxTerrainHeight);
            material.SetInt("quadtree_size", patchSize);
            material.SetFloat("terrain_covered_distance", coveredDistance);
            material.SetInt("plane_size", PlaneSize);
            material.SetInt("rowLength", RowLength);
            material.SetInt("k", K);
            material.SetVector("quadtree_position", new Vector2(-0.5f, -0.5f));
        }

        private void LateUpdate()
        {
            if (!IsReady) return;
            Camera cam = viewCamera != null ? viewCamera : Camera.main;
            if (cam != null)
            {
                Vector3 p = cam.transform.position;
                var camUV = new Vector2(p.x, p.z) / patchSize;
                float rTan = Mathf.Tan(Camera.VerticalToHorizontalFieldOfView(cam.fieldOfView, cam.aspect) * Mathf.Deg2Rad / 2f);
                MaterialInstance.SetVector(CamPosUvId, camUV);
                MaterialInstance.SetFloat(RTanHFovId, rTan);
                if (Overlay != null)
                {
                    // Same camera values as the terrain draw, so the overlay is tessellated exactly like it.
                    Overlay.SetVector(CamPosUvId, camUV);
                    Overlay.SetFloat(RTanHFovId, rTan);
                }
            }
            if (DrawTerrain) Graphics.DrawMeshInstancedIndirect(gridMesh, 0, MaterialInstance, bounds, args, 0, null, ShadowCastingMode.Off, true);
            if (Overlay != null) Graphics.DrawMeshInstancedIndirect(gridMesh, 0, Overlay, bounds, args, 0, null, ShadowCastingMode.Off, true);
        }

        private void OnDestroy()
        {
            keys?.Release();
            counters?.Release();
            args?.Release();
            leaves?.Release();
            keys = counters = args = null;
            leaves = null;
            if (MaterialInstance != null) Destroy(MaterialInstance);
            if (gridMesh != null) Destroy(gridMesh);
            if (sideMesh != null) Destroy(sideMesh);
            IsReady = false;
        }

        /// <summary>Four walls from the patch edge down to a flat base, one quad strip per edge, facing outwards.</summary>
        private static Mesh BuildSides(int size, float step, float depth)
        {
            float half = size * 0.5f;
            int segments = Mathf.Max(1, Mathf.RoundToInt(size / step));
            // Start corner and direction of each edge, chosen so the strip runs left to right seen from outside.
            Vector2[] starts = { new Vector2(-half, -half), new Vector2(half, -half), new Vector2(half, half), new Vector2(-half, half) };
            Vector2[] directions = { Vector2.right, Vector2.up, Vector2.left, Vector2.down };
            Vector3[] normals = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };

            float lowest = float.MaxValue;
            for (int e = 0; e < 4; e++)
                for (int i = 0; i <= segments; i++)
                    lowest = Mathf.Min(lowest, MaterialPatchShape.Height(starts[e] + directions[e] * (i * step)));
            float bottom = lowest - depth;

            int perEdge = (segments + 1) * 2;
            var vertices = new Vector3[perEdge * 4];
            var vertexNormals = new Vector3[perEdge * 4];
            var triangles = new int[segments * 6 * 4];
            int t = 0;
            for (int e = 0; e < 4; e++)
            {
                int baseVertex = e * perEdge;
                for (int i = 0; i <= segments; i++)
                {
                    Vector2 p = starts[e] + directions[e] * (i * step);
                    vertices[baseVertex + i * 2] = new Vector3(p.x, bottom, p.y);
                    vertices[baseVertex + i * 2 + 1] = new Vector3(p.x, MaterialPatchShape.Height(p), p.y);
                    vertexNormals[baseVertex + i * 2] = normals[e];
                    vertexNormals[baseVertex + i * 2 + 1] = normals[e];
                }
                for (int i = 0; i < segments; i++)
                {
                    int b0 = baseVertex + i * 2, t0 = b0 + 1, b1 = b0 + 2, t1 = b0 + 3;
                    triangles[t++] = b0; triangles[t++] = t0; triangles[t++] = t1;
                    triangles[t++] = b0; triangles[t++] = t1; triangles[t++] = b1;
                }
            }
            var mesh = new Mesh { name = "Material Patch Sides" };
            mesh.vertices = vertices;
            mesh.normals = vertexNormals;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }
    }
}
