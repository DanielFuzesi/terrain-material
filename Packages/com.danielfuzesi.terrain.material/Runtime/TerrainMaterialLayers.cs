namespace DanielFuzesi.Terrain.Material
{
    /// <summary>
    /// Layer order of the material's weight input (the "biome_weights" buffer). Mirrors
    /// Shaders/Terrain/TerrainMaterialLayers.hlsl: change both or neither.
    /// </summary>
    public static class TerrainMaterialLayers
    {
        /// <summary>Weights per texel: the _Mountain*, _Plains* and _Desert* layers, in that order.</summary>
        public const int LayerCount = 3;
        /// <summary>Shown on steep ground whatever the weights (the _Mountain* layer).</summary>
        public const int RockLayer = 0;
        /// <summary>Used where a texel carries no weight (the _Plains* layer).</summary>
        public const int DefaultLayer = 1;
    }
}
