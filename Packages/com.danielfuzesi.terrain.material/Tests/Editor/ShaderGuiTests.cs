namespace DanielFuzesi.Terrain.Material.Tests
{
    using System.IO;
    using System.Text.RegularExpressions;
    using DanielFuzesi.Terrain.Material.Editor;
    using NUnit.Framework;
    using UnityEditor;

    public class ShaderGuiTests
    {
        [Test]
        public void CustomEditorResolves()
        {
            string text = File.ReadAllText(Path.GetFullPath(TerrainMaterialVerification.ShaderPath));
            Match match = Regex.Match(text, "CustomEditor\\s+\"([^\"]+)\"");
            Assert.IsTrue(match.Success, "The terrain shader names no CustomEditor.");
            Assert.AreEqual(typeof(ProceduralTerrainShaderGUI).FullName, match.Groups[1].Value);
            Assert.IsTrue(typeof(ShaderGUI).IsAssignableFrom(typeof(ProceduralTerrainShaderGUI)));
        }
    }
}
