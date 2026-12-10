namespace DanielFuzesi.Terrain.Material.Tests
{
    using System.Collections.Generic;
    using NUnit.Framework;
    using UnityEditor;
    using UnityEngine;

    public class PackageShaderTests
    {
        private const string PackageRoot = "Packages/com.danielfuzesi.terrain.material";

        [Test]
        public void PackageShadersCompileClean()
        {
            var problems = new List<string>();
            int shaders = 0, computes = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { PackageRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                if (shader == null) continue;
                shaders++;
                if (ShaderUtil.ShaderHasError(shader)) problems.Add(path + ": has errors");
                if (path.EndsWith("HazeSky.shader") && ShaderUtil.GetShaderMessageCount(shader) != 0)
                    problems.Add(path + ": " + ShaderUtil.GetShaderMessageCount(shader) + " messages");
            }
            foreach (string guid in AssetDatabase.FindAssets("t:ComputeShader", new[] { PackageRoot }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(path);
                if (compute == null) continue;
                computes++;
                int count = ShaderUtil.GetComputeShaderMessageCount(compute);
                if (count != 0) problems.Add(path + ": " + count + " compute messages");
            }
            Assert.AreEqual(2, shaders, "Expected the terrain and sky shaders.");
            Assert.AreEqual(1, computes, "Expected the verification compute.");
            Assert.IsEmpty(problems, string.Join("\n", problems));
        }
    }
}
