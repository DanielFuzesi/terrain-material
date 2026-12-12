namespace DanielFuzesi.Terrain.Material.Samples
{
    using DanielFuzesi.Terrain.Quadtree;
    using Unity.Collections;
    using UnityEngine;

    /// <summary>
    /// Fills the leaves of a fixed patch from a baked file instead of generating terrain: BakedPatch.compute copies one
    /// grid point into each leaf texel, so the patch needs no world generator.
    ///
    /// File layout (little endian, 32-bit words):
    ///   header, 6 words: magic 0x3154504D ("MPT1"), grid points per side (uint), patch size in metres (float),
    ///   maxTerrainHeight in metres (float), x and z of the compass direction towards the sun the terrain shadows were
    ///   baked for (float, unit length);
    ///   then 5 words per grid point, rows from south to north (z), x from west to east fastest; words 1 to 4 hold two
    ///   half floats each, the first in the low 16 bits:
    ///   [0] height / maxTerrainHeight (float);
    ///   [1] normal.x, normal.z;
    ///   [2] temperature, gully mask;
    ///   [3] sun horizon, weight 0;
    ///   [4] weight 1, weight 2.
    /// Weights are in the material's layer order (rock, default, sand). The grid point at the patch centre is (0, 0) in
    /// world metres, and the grid must match the leaves: 2^level x 64 + 1 points over the patch size.
    /// </summary>
    public sealed class BakedPatchSource : TerrainHeightSource
    {
        public const uint Magic = 0x3154504D;
        public const int HeaderWords = 6;
        public const int WordsPerPoint = 5;

        [Tooltip("BakedPatch.compute.")]
        [SerializeField] private ComputeShader bakedCompute;
        [Tooltip("The baked terrain, Data/MaterialPatchTerrain.bytes.")]
        [SerializeField] private TextAsset bakedTerrain;

        private ComputeBuffer terrain;
        private int kernel = -1;
        private int grid;
        private float texel;

        public override TerrainLeafChannels Channels => TerrainLeafChannels.SurfaceMask | TerrainLeafChannels.LayerWeights;
        public override int LayerWeightCount => TerrainMaterialLayers.LayerCount;

        public override bool Initialize(TerrainLeafResources leaves)
        {
            if (bakedCompute == null || bakedTerrain == null)
            {
                Debug.LogError("[BakedPatchSource] the compute shader or the baked terrain is not set.", this);
                return false;
            }
            kernel = bakedCompute.FindKernel("baked_patch");
            if (!TerrainLeafLayout.IsGenerationKernel(bakedCompute, kernel, out string error))
            {
                Debug.LogError("[BakedPatchSource] " + error, this);
                return false;
            }

            NativeArray<uint> words = bakedTerrain.GetData<uint>();
            int expectedGrid = (1 << leaves.MaxLevel) * leaves.PlaneSize + 1;
            if (words.Length < HeaderWords || words[0] != Magic)
            {
                Debug.LogError("[BakedPatchSource] " + bakedTerrain.name + " is not a baked patch file.", this);
                return false;
            }
            int fileGrid = (int)words[1];
            float fileSize = System.BitConverter.Int32BitsToSingle((int)words[2]);
            float fileHeight = System.BitConverter.Int32BitsToSingle((int)words[3]);
            if (fileGrid != expectedGrid || fileSize != leaves.QuadTreeSize || fileHeight != leaves.MaxTerrainHeight
                || words.Length != HeaderWords + fileGrid * fileGrid * WordsPerPoint)
            {
                Debug.LogError($"[BakedPatchSource] {bakedTerrain.name} holds {fileGrid} points per side over {fileSize} m with height {fileHeight} m; "
                               + $"the patch needs {expectedGrid} points over {leaves.QuadTreeSize} m with height {leaves.MaxTerrainHeight} m.", this);
                return false;
            }

            grid = fileGrid;
            texel = fileSize / (fileGrid - 1);
            int count = grid * grid * WordsPerPoint;
            terrain?.Release();
            terrain = new ComputeBuffer(count, sizeof(uint), ComputeBufferType.Structured);
            terrain.SetData(words, HeaderWords, 0, count);
            Rebind(leaves);
            return true;
        }

        public override void Rebind(TerrainLeafResources leaves)
        {
            leaves.BindGenerationInputs(bakedCompute, kernel);
            bakedCompute.SetBuffer(kernel, "baked_terrain", terrain);
            bakedCompute.SetInt("baked_grid", grid);
            bakedCompute.SetFloat("baked_texel", texel);
        }

        public override void Generate(in TerrainLeafFrame frame)
        {
            frame.BindPerFrame(bakedCompute, kernel);
            bakedCompute.DispatchIndirect(kernel, frame.DispatchArgs);
        }

        public override void Release()
        {
            terrain?.Release();
            terrain = null;
        }
    }
}
