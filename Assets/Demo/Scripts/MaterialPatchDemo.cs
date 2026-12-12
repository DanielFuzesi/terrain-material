namespace DanielFuzesi.Terrain.Material.Samples
{
    using System.Runtime.InteropServices;
    using DanielFuzesi.Terrain.Quadtree;
    using Unity.Collections;
    using UnityEngine;
    using UnityEngine.Rendering;

    /// <summary>
    /// Draws a fixed square patch with the terrain material. At start its height source fills the leaves of the patch
    /// once (height, normal, temperature, gully mask, sun horizon and three layer weights, in the quadtree package's leaf
    /// layout), and the leaves are bound to an instance of the material the way the quadtree manager does. The side
    /// walls follow the generated heights: they are built from a one-time asynchronous readback of the leaves. Every
    /// frame it updates the camera uniforms and makes one indirect draw, or two while an overlay is set.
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
        [Tooltip("The source that fills the leaves once at start, for example BakedPatchSource.")]
        [SerializeField] private TerrainHeightSource heightSource;
        [SerializeField] private Camera viewCamera;
        [SerializeField] private MeshFilter sides;
        [Tooltip("Width of the square patch in metres.")]
        [SerializeField] private int patchSize = 8000;
        [Tooltip("Leaf level: the patch is split into 4^level leaves.")]
        [SerializeField, Range(0, 3)] private int leafLevel = 2;
        [SerializeField] private float maxTerrainHeight = 3500f;
        [Tooltip("Distance the material fades into haze by, in metres.")]
        [SerializeField] private float coveredDistance = 62500f;
        [Tooltip("Depth of the side walls below the lowest point of the patch, in metres.")]
        [SerializeField] private float baseDepth = 450f;

        private ComputeBuffer keys;
        private ComputeBuffer counters;
        private ComputeBuffer args;
        private ComputeBuffer dispatchArgs;
        private TerrainLeafResources leaves;
        private Mesh gridMesh;
        private Mesh sideMesh;
        private Bounds bounds;
        private AsyncGPUReadbackRequest wallReadback;
        private bool wallsPending;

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

        /// <summary>The source that filled the leaves.</summary>
        public TerrainHeightSource HeightSource => heightSource;

        /// <summary>The leaf channels, filled at start. Null before Start and after OnDestroy.</summary>
        public TerrainLeafResources Leaves => leaves;

        /// <summary>Number of leaves: 4^LeafLevel. Leaf i has morton code i and is stored in texture layer i.</summary>
        public int LeafCount => 1 << (2 * leafLevel);

        public int LeafLevel => leafLevel;
        public int PatchSize => patchSize;
        public float MaxTerrainHeight => maxTerrainHeight;

        /// <summary>
        /// Column (x, towards +x) and row (y, towards +z) of the leaf with this morton code in the patch's grid of
        /// 2^level by 2^level leaves, from the quadtree's own key decoding.
        /// </summary>
        public static Vector2Int LeafCell(int leafIndex, int level)
        {
            var key = new MortonKeyDecoder.QuadTreeKey { morton = (uint)leafIndex, level = (uint)level };
            Vector2 translation = MortonKeyDecoder.GetNodeTranslation(key, MortonKeyDecoder.GetNodeScale(key));
            int cells = 1 << level;
            return new Vector2Int(Mathf.RoundToInt(translation.x * cells), Mathf.RoundToInt(translation.y * cells));
        }

        private void Start()
        {
            if (terrainMaterial == null || heightSource == null)
            {
                Debug.LogError("[MaterialPatchDemo] the terrain material or the height source is not set.");
                enabled = false;
                return;
            }

            int leafCount = LeafCount;
            var keyData = new MortonKeyDecoder.QuadTreeKey[leafCount];
            for (int i = 0; i < leafCount; i++)
                keyData[i] = new MortonKeyDecoder.QuadTreeKey { morton = (uint)i, level = (uint)leafLevel, gen = 0, index = i };
            keys = new ComputeBuffer(leafCount, Marshal.SizeOf<MortonKeyDecoder.QuadTreeKey>());
            keys.SetData(keyData);
            counters = new ComputeBuffer(3, sizeof(uint));
            counters.SetData(new[] { (uint)leafCount, (uint)leafCount, (uint)leafCount });

            float texel = patchSize / (float)(1 << leafLevel) / PlaneSize;
            leaves = TerrainLeafResources.Allocate(leafCount, PlaneSize, patchSize, leafLevel, maxTerrainHeight, texel,
                heightSource.Channels, heightSource.LayerWeightCount, counters);
            if (!heightSource.Initialize(leaves))
            {
                Debug.LogError("[MaterialPatchDemo] the height source could not be initialized.");
                ReleaseResources();
                enabled = false;
                return;
            }

            // One generation pass over every leaf, through the same indirect dispatch the quadtree manager uses.
            int groups = Mathf.CeilToInt(RowLength / (float)TerrainLeafLayout.GenerationGroupSize);
            dispatchArgs = new ComputeBuffer(3, sizeof(uint), ComputeBufferType.IndirectArguments);
            dispatchArgs.SetData(new[] { (uint)groups, (uint)groups, (uint)leafCount });
            heightSource.Generate(new TerrainLeafFrame(keys, dispatchArgs, new Vector2(-0.5f, -0.5f), true));

            gridMesh = new Mesh { name = "Material Patch Leaf" };
            GridMeshGenerator.GenerateChunkMeshInstance(ref gridMesh, ChunkSize);
            args = new ComputeBuffer(5, sizeof(uint), ComputeBufferType.IndirectArguments);
            args.SetData(new[] { gridMesh.GetIndexCount(0), (uint)leafCount, gridMesh.GetIndexStart(0), gridMesh.GetBaseVertex(0), 0u });

            MaterialInstance = new Material(terrainMaterial) { name = terrainMaterial.name + " (Patch)" };
            BindLeaves(MaterialInstance);

            bounds = new Bounds(new Vector3(0f, maxTerrainHeight * 0.5f, 0f), new Vector3(patchSize + 2f, maxTerrainHeight + 2f, patchSize + 2f));

            // The walls need the generated heights on the CPU: read every leaf back once, without waiting for it.
            wallReadback = AsyncGPUReadback.Request(leaves.HeightNormal, 0, 0, RowLength, 0, RowLength, 0, leafCount, TextureFormat.RGBAFloat);
            wallsPending = true;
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
            if (wallsPending) PollWalls();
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

        // Builds the walls once the leaf readback has arrived; the patch is ready from then on.
        private void PollWalls()
        {
            if (wallReadback.hasError)
            {
                wallsPending = false;
                Debug.LogError("[MaterialPatchDemo] the leaf readback for the side walls failed.");
                enabled = false;
                return;
            }
            if (!wallReadback.done) return;
            wallsPending = false;

            int cells = 1 << leafLevel;
            int grid = cells * PlaneSize + 1;
            var heights = new float[grid * grid];
            for (int leaf = 0; leaf < LeafCount; leaf++)
            {
                Vector2Int cell = LeafCell(leaf, leafLevel);
                NativeArray<Vector4> texels = wallReadback.GetData<Vector4>(leaf);
                // Texel row = world z (the kernel's id.y), column = world x; neighbouring leaves share their edge texels.
                for (int tz = 0; tz < RowLength; tz++)
                    for (int tx = 0; tx < RowLength; tx++)
                        heights[(cell.y * PlaneSize + tz) * grid + cell.x * PlaneSize + tx] = texels[tz * RowLength + tx].w * maxTerrainHeight;
            }

            if (sides != null)
            {
                float texel = patchSize / (float)(1 << leafLevel) / PlaneSize;
                sideMesh = BuildSides(patchSize, texel, grid, heights, baseDepth);
                sides.sharedMesh = sideMesh;
            }
            IsReady = true;
        }

        private void OnDestroy()
        {
            heightSource?.Release();
            ReleaseResources();
            if (MaterialInstance != null) Destroy(MaterialInstance);
            if (gridMesh != null) Destroy(gridMesh);
            if (sideMesh != null) Destroy(sideMesh);
            wallsPending = false;
            IsReady = false;
        }

        private void ReleaseResources()
        {
            keys?.Release();
            counters?.Release();
            args?.Release();
            dispatchArgs?.Release();
            leaves?.Release();
            keys = counters = args = dispatchArgs = null;
            leaves = null;
        }

        /// <summary>
        /// Four walls from the patch edge down to a flat base a depth below the lowest point of the patch, one quad strip
        /// per edge, facing outwards. Heights are the generated grid points, row by row from south to north (z), x fastest.
        /// </summary>
        private static Mesh BuildSides(int size, float step, int grid, float[] heights, float depth)
        {
            float half = size * 0.5f;
            int segments = grid - 1;
            // Start corner (grid point) and direction of each edge, chosen so the strip runs left to right seen from outside.
            Vector2Int[] starts = { new Vector2Int(0, 0), new Vector2Int(segments, 0), new Vector2Int(segments, segments), new Vector2Int(0, segments) };
            Vector2Int[] directions = { Vector2Int.right, Vector2Int.up, Vector2Int.left, Vector2Int.down };
            Vector3[] normals = { Vector3.back, Vector3.right, Vector3.forward, Vector3.left };

            float lowest = float.MaxValue;
            foreach (float height in heights) lowest = Mathf.Min(lowest, height);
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
                    Vector2Int g = starts[e] + directions[e] * i;
                    float x = -half + g.x * step, z = -half + g.y * step;
                    vertices[baseVertex + i * 2] = new Vector3(x, bottom, z);
                    vertices[baseVertex + i * 2 + 1] = new Vector3(x, heights[g.y * grid + g.x], z);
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
