namespace DanielFuzesi.Terrain.Material.Tests
{
    using System.IO;
    using System.Text.RegularExpressions;
    using DanielFuzesi.Terrain.Quadtree;
    using NUnit.Framework;

    public class TerrainMaterialLayersTests
    {
        private static int HlslDefine(string text, string name)
        {
            Match match = Regex.Match(text, @"#define " + name + @" (\d+)");
            Assert.IsTrue(match.Success, name + " is not defined in TerrainMaterialLayers.hlsl");
            return int.Parse(match.Groups[1].Value);
        }

        [Test]
        public void HlslMatchesCSharp()
        {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssetPath("Packages/com.danielfuzesi.terrain.material/package.json");
            Assert.IsNotNull(package, "The material package is not registered.");
            string text = File.ReadAllText(Path.Combine(package.resolvedPath, "Shaders/Terrain/TerrainMaterialLayers.hlsl"));
            Assert.AreEqual(TerrainMaterialLayers.LayerCount, HlslDefine(text, "TERRAIN_MATERIAL_LAYER_COUNT"));
            Assert.AreEqual(TerrainMaterialLayers.RockLayer, HlslDefine(text, "TERRAIN_MATERIAL_ROCK_LAYER"));
            Assert.AreEqual(TerrainMaterialLayers.DefaultLayer, HlslDefine(text, "TERRAIN_MATERIAL_DEFAULT_LAYER"));
        }

        [Test]
        public void WeightIndexMatchesQuadtreeLayout()
        {
            // The material's get_biome_weight_index for texel (64, 64) of leaf 255, plus layer 2.
            int expected = (64 * 65 + 64) * 3 + 255 * 65 * 65 * 3 + 2;
            Assert.AreEqual(expected, TerrainLeafLayout.LayerWeightIndex(64, 64, 255, 2, 65, TerrainMaterialLayers.LayerCount));
        }
    }
}
