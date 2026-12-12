using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Worldgen;
using UnityEngine;

/// <summary>
/// Height source of the demo scene: Terrain Worldgen's quadtree bridge (QuadtreeWorldgenSource) with the fixed seeds of
/// terrain-worldgen's Floating Patch demo, so the material demo shows the same generated patch. The bridge does the
/// work; this source only replaces its seeds.
/// </summary>
public sealed class FixedSeedWorldgenSource : TerrainHeightSource
{
    [Tooltip("The worldgen bridge that generates the leaves.")]
    [SerializeField] private QuadtreeWorldgenSource worldgen;
    [Tooltip("The generated TerrainHeights.compute the bridge dispatches.")]
    [SerializeField] private ComputeShader heightsCompute;
    [SerializeField] private int seedRoot = 104729;

    public int SeedRoot => seedRoot;

    public override TerrainLeafChannels Channels => worldgen != null ? worldgen.Channels : TerrainLeafChannels.None;
    public override int LayerWeightCount => worldgen != null ? worldgen.LayerWeightCount : 0;

    public override bool Initialize(TerrainLeafResources leaves)
    {
        if (worldgen == null || heightsCompute == null)
        {
            Debug.LogError("[FixedSeedWorldgenSource] the worldgen bridge or its heights compute shader is not set.", this);
            return false;
        }
        if (!worldgen.Initialize(leaves)) return false;
        ApplySeeds();
        return true;
    }

    public override void Rebind(TerrainLeafResources leaves)
    {
        worldgen.Rebind(leaves);
        ApplySeeds();
    }

    public override void Generate(in TerrainLeafFrame frame) => worldgen.Generate(frame);

    public override void BindMaterial(Material material) => worldgen.BindMaterial(material);

    public override void Release() => worldgen?.Release();

    private void ApplySeeds()
    {
        // Same seeds as the Floating Patch demo of terrain-worldgen (WorldgenPatchDemo.SetSeeds), so this demo shows the
        // same patch. The bridge takes random seeds from SeedManager and sets them in Rebind, so they are replaced after it.
        unchecked
        {
            heightsCompute.SetInt("HUMIDITY_SEED", seedRoot + 11);
            heightsCompute.SetInt("TEMPERATURE_SEED", seedRoot + 29);
            heightsCompute.SetInt("ELEVATION_SEED", seedRoot + 47);
            heightsCompute.SetInt("WARP_SEED", seedRoot + 59);
            heightsCompute.SetInt("LANDFORM_SEED", seedRoot + 71);
        }
    }
}
