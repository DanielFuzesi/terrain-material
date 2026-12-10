namespace DanielFuzesi.Terrain.Material.Editor
{
    using System;
    using System.Collections.Generic;
    using System.IO;
    using UnityEditor;
    using UnityEngine;

    /// <summary>
    /// Checks the terrain material on this machine's GPU: the sampling helpers (layer weights, texel centres, normal
    /// blending, height blending, tile rotation) against known values, and a compile of every keyword set the
    /// inspector and URP can produce. Batch use (needs a graphics device, no -quit):
    ///   -batchmode -projectPath . -executeMethod DanielFuzesi.Terrain.Material.Editor.TerrainMaterialVerification.RunBatch -logFile log
    /// The report goes to Logs/TerrainMaterialVerification.txt.
    /// </summary>
    public static class TerrainMaterialVerification
    {
        public const string ShaderPath = "Packages/com.danielfuzesi.terrain.material/Shaders/Terrain/ProceduralTerrain.shader";
        public const string SkyShaderPath = "Packages/com.danielfuzesi.terrain.material/Shaders/Environment/HazeSky.shader";
        public const string SamplingComputePath = "Packages/com.danielfuzesi.terrain.material/Editor/Verification/TerrainBlendingSampling.compute";
        public const string ReportPath = "Logs/TerrainMaterialVerification.txt";

        /// <summary>Runs the sampling helpers on the GPU and checks 18 outputs. Throws on the first failed check.</summary>
        public static string VerifySampling()
        {
            ComputeBuffer weights = null;
            ComputeBuffer output = null;
            try
            {
                var compute = AssetDatabase.LoadAssetAtPath<ComputeShader>(SamplingComputePath);
                if (compute == null) throw new InvalidOperationException("Could not load " + SamplingComputePath + ".");
                float[] data = {
                    1,0,0, 0,2,0, 0,0,3, 1,1,1,
                    0,0,0, 0,0,0, 0,0,0, 0,0,0,
                    1,2,1, 1,2,1, 1,2,1, 1,2,1
                };
                weights = new ComputeBuffer(data.Length, sizeof(float));
                weights.SetData(data);
                output = new ComputeBuffer(18, sizeof(float) * 4);
                int kernel = compute.FindKernel("Verify");
                compute.SetInt("plane_size", 1);
                compute.SetInt("rowLength", 2);
                compute.SetFloat("_BlendDepth", 0.1f);
                compute.SetFloat("_BlendHeightStrength", 0.5f);
                compute.SetBuffer(kernel, "biome_weights", weights);
                compute.SetBuffer(kernel, "results", output);
                compute.Dispatch(kernel, 1, 1, 1);
                var actual = new Vector4[18];
                output.GetData(actual);
                Vector4[] expected = {
                    new Vector4(2f/9, 1f/3, 4f/9, 1),
                    new Vector4(1,0,0,1), new Vector4(1f/3,1f/3,1f/3,1),
                    new Vector4(0,1,0,1), new Vector4(0.25f,0.5f,0.25f,1),
                    new Vector4(0.25f,0.75f,0,1), new Vector4(0.25f,0.75f,0,1),
                    new Vector4(0,1,0,1), new Vector4(0.6f,0.8f,0,1)
                };
                for (int i = 0; i < expected.Length; i++)
                    if (!(Vector4.Distance(actual[i], expected[i]) < 0.0001f))
                        throw new Exception("GPU case " + i + ": " + actual[i] + " expected " + expected[i]);
                if (!(Vector4.Distance(actual[9], actual[10]) < 0.001f))
                    throw new Exception("Weight interpolation has a discontinuity.");
                for (int i = 0; i <= 4; i++)
                    if (Mathf.Abs(actual[i].x + actual[i].y + actual[i].z - 1) > 0.0001f)
                        throw new Exception("Weight sum changes equal-color brightness.");
                Vector4[] expectedBlend = {
                    new Vector4(1,0,0,1), new Vector4(0,1,0,1), new Vector4(0.625f,0.375f,0,1), new Vector4(0.5f,0.5f,0,1)
                };
                for (int i = 0; i < expectedBlend.Length; i++)
                    if (!(Vector4.Distance(actual[11 + i], expectedBlend[i]) < 0.0001f))
                        throw new Exception("Height blend case " + i + ": " + actual[11 + i] + " expected " + expectedBlend[i]);
                if (!(Vector4.Distance(actual[14], actual[15]) < 0.01f))
                    throw new Exception("Height blend has a discontinuity.");
                if (!(Vector4.Distance(actual[16], new Vector4(0, 1, 0, 1)) < 0.0001f))
                    throw new Exception("rotate_uv quarter turn: " + actual[16]);
                if (!(Vector4.Distance(actual[17], new Vector4(0.3f, -0.7f, 0, 1)) < 0.0001f))
                    throw new Exception("rotate_uv inverse does not undo the rotation: " + actual[17]);
                return "PASS: 18 GPU outputs: bilinear interpolation, normalization, clamp edges, zero-weight fallback, last slice, texel centers, RNM flat/slope normals, continuity, height-based material blending and tile rotation with its inverse.";
            }
            finally
            {
                if (weights != null) weights.Release();
                if (output != null) output.Release();
            }
        }

        /// <summary>
        /// Compiles the terrain shader for every keyword set the inspector and URP produce: 4 debug modes x parallax
        /// x triplanar x 4 main-light shadow modes with exponential fog, plus the three other fog modes on the
        /// default set (67 requests). Throws when the terrain or sky shader has an error.
        /// </summary>
        public static string VerifyShaderVariants()
        {
            Material material = null;
            bool previousAsync = ShaderUtil.allowAsyncCompilation;
            try
            {
                ShaderUtil.allowAsyncCompilation = false;
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
                if (shader == null) throw new InvalidOperationException("Could not load " + ShaderPath + ".");
                var sky = AssetDatabase.LoadAssetAtPath<Shader>(SkyShaderPath);
                if (sky == null) throw new InvalidOperationException("Could not load " + SkyShaderPath + ".");
                material = new Material(shader);
                string[] debug = { "_DEBUGMODE_OFF", "_DEBUGMODE_WHITE", "_DEBUGMODE_NORMAL", "_DEBUGMODE_EROSION" };
                string[] shadows = { "", "_MAIN_LIGHT_SHADOWS", "_MAIN_LIGHT_SHADOWS_CASCADE", "_MAIN_LIGHT_SHADOWS_SCREEN" };
                string[] common = { "_CLUSTER_LIGHT_LOOP", "_SHADOWS_SOFT", "_SHADOWS_SOFT_MEDIUM", "_ADDITIONAL_LIGHT_SHADOWS" };
                int requests = 0;
                foreach (string d in debug)
                for (int p = 0; p < 2; p++)
                for (int t = 0; t < 2; t++)
                foreach (string s in shadows)
                {
                    material.shaderKeywords = new[] { d };
                    foreach (string k in common) material.EnableKeyword(k);
                    material.EnableKeyword("FOG_EXP2");
                    if (p == 1) material.EnableKeyword("_USE_PARALLAX_MAPPING_ON");
                    if (t == 1) material.EnableKeyword("_USE_TRIPLANAR_MAPPING_ON");
                    if (s.Length > 0) material.EnableKeyword(s);
                    ShaderUtil.CompilePass(material, 0, true);
                    requests++;
                }
                foreach (string fog in new[] { "", "FOG_LINEAR", "FOG_EXP" })
                {
                    material.shaderKeywords = new[] { "_DEBUGMODE_OFF", "_USE_PARALLAX_MAPPING_ON", "_USE_TRIPLANAR_MAPPING_ON", "_MAIN_LIGHT_SHADOWS_CASCADE" };
                    foreach (string k in common) material.EnableKeyword(k);
                    if (fog.Length > 0) material.EnableKeyword(fog);
                    ShaderUtil.CompilePass(material, 0, true);
                    requests++;
                }

                var warnings = new List<string>();
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                {
                    if (message.severity == UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error)
                        throw new Exception("Terrain shader error: " + message.message + " (" + message.platform + ", line " + message.line + ")");
                    warnings.Add("Warning: " + message.message);
                }
                if (ShaderUtil.ShaderHasError(sky))
                    throw new Exception("The haze sky shader has errors.");
                string result = "PASS: " + requests + " terrain shader variant compile requests; shader supported=" + shader.isSupported;
                if (warnings.Count > 0) result += "\n" + string.Join("\n", warnings);
                return result;
            }
            finally
            {
                ShaderUtil.allowAsyncCompilation = previousAsync;
                if (material != null) UnityEngine.Object.DestroyImmediate(material);
            }
        }

        /// <summary>Both checks; throws when compute shaders are unsupported or a check fails.</summary>
        public static string Run()
        {
            if (!SystemInfo.supportsComputeShaders)
                throw new InvalidOperationException("Compute shaders are not supported on this device (is -nographics set?).");
            return VerifySampling() + "\n" + VerifyShaderVariants();
        }

        public static void RunBatch()
        {
            int code;
            string text;
            try
            {
                text = "PASS - " + DateTime.UtcNow.ToString("o") + "\n" + Run() + "\n";
                code = 0;
            }
            catch (Exception e)
            {
                text = "FAIL - " + DateTime.UtcNow.ToString("o") + "\n" + e + "\n";
                code = 1;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(ReportPath));
            File.WriteAllText(ReportPath, text);
            Debug.Log("[TerrainMaterialVerification] " + text);
            EditorApplication.Exit(code);
        }

        [MenuItem("Tools/Terrain/Verify Terrain Material")]
        private static void RunFromMenu()
        {
            try
            {
                Debug.Log(Run());
            }
            catch (Exception e)
            {
                Debug.LogError(e.Message);
            }
        }
    }
}
