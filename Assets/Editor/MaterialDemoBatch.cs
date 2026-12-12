using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using DanielFuzesi.Terrain.Material.Samples;
using DanielFuzesi.Terrain.Quadtree;
using DanielFuzesi.Terrain.Staging;
using DanielFuzesi.Terrain.Worldgen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>Batch checks of the Material Patch demo.</summary>
public static class MaterialDemoBatch
{
    private const string SampleSceneSource = "Packages/com.danielfuzesi.terrain.material/Samples~/MaterialPatch/MaterialPatch.unity";
    private const string CheckFolder = "Assets/__SampleBakeCheck";

    /// <summary>
    /// Checks that the sample scene bakes the staging values: every profile field (capture fields excepted) equals
    /// the same-named DemoLook field in the scene and the C# initialiser of a fresh DemoLook, the hero view equals
    /// heroPose, and the staged scene's rig uses the sample's subject size, framing and turntable switches.
    /// The sample scene is not imported in this project, so the check imports a temporary copy (its scripts resolve to
    /// the twins in Assets/Demo, which share their GUIDs) and deletes it afterwards.
    /// Batch: -batchmode -executeMethod MaterialDemoBatch.CheckSampleBake (exit 0 all equal, 1 otherwise).
    /// </summary>
    public static void CheckSampleBake()
    {
        int exitCode = 1;
        try
        {
            var differences = new List<string>();
            int equal = 0;

            Directory.CreateDirectory(CheckFolder);
            string sceneCopy = CheckFolder + "/MaterialPatch.unity";
            File.Copy(SampleSceneSource, sceneCopy, true);
            File.Copy(SampleSceneSource + ".meta", sceneCopy + ".meta", true);
            AssetDatabase.ImportAsset(sceneCopy, ImportAssetOptions.ForceSynchronousImport);

            // Load the profile after opening the scene: opening a scene unloads assets held only by a local variable.
            EditorSceneManager.OpenScene(sceneCopy, OpenSceneMode.Single);
            var profile = AssetDatabase.LoadAssetAtPath<TerrainStagingProfile>(MaterialDemoSceneBuilder.ProfilePath);
            if (profile == null) throw new InvalidOperationException("staging profile not found");
            DemoLook[] looks = UnityEngine.Object.FindObjectsByType<DemoLook>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (looks.Length != 1) throw new InvalidOperationException("expected one DemoLook in the sample scene, found " + looks.Length);
            CompareLook("scene", looks[0], profile, differences, ref equal);

            var temp = new GameObject("Sample Bake Check");
            try
            {
                CompareLook("initialiser", temp.AddComponent<DemoLook>(), profile, differences, ref equal);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(temp);
            }

            var sample = new SerializedObject(looks[0]);
            float size = sample.FindProperty("subjectSize").floatValue;
            bool frame = sample.FindProperty("frameCamera").boolValue;
            bool rotate = sample.FindProperty("rotateSubject").boolValue;
            EditorSceneManager.OpenScene(MaterialDemoSceneBuilder.StagedScenePath, OpenSceneMode.Single);
            StagingRig[] rigs = UnityEngine.Object.FindObjectsByType<StagingRig>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (rigs.Length != 1) throw new InvalidOperationException("expected one StagingRig in the staged scene, found " + rigs.Length);
            var rig = new SerializedObject(rigs[0]);
            Count("rig.subjectSize", rig.FindProperty("subjectSize").floatValue == size, size, rig.FindProperty("subjectSize").floatValue, differences, ref equal);
            Count("rig.frameCamera", rig.FindProperty("frameCamera").boolValue == frame, frame, rig.FindProperty("frameCamera").boolValue, differences, ref equal);
            Count("rig.rotateSubject", rig.FindProperty("rotateSubject").boolValue == rotate, rotate, rig.FindProperty("rotateSubject").boolValue, differences, ref equal);

            foreach (string d in differences) Debug.LogError("[SampleBake] " + d);
            if (differences.Count == 0) Debug.Log($"[SampleBake] {equal} fields equal");
            exitCode = differences.Count == 0 ? 0 : 1;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            exitCode = 1;
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(CheckFolder);
        }
        EditorApplication.Exit(exitCode);
    }

    /// <summary>
    /// Checks the showcase target of the demo scene without Play mode: builds the patch, binds the staging pass, checks
    /// what each blend draws, and that 1000 blend changes with the per-frame draw allocate no managed memory.
    /// Allocations are counted with the profiler's GC.Alloc marker (GC.GetAllocatedBytesForCurrentThread stays at 0 in
    /// the editor), after a positive control.
    /// Batch: -batchmode -executeMethod MaterialDemoBatch.CheckShowcase (exit 0 pass, 1 fail).
    /// </summary>
    public static void CheckShowcase()
    {
        try
        {
            EditorSceneManager.OpenScene(MaterialDemoSceneBuilder.StagedScenePath, OpenSceneMode.Single);
            MaterialPatchDemo[] demos = UnityEngine.Object.FindObjectsByType<MaterialPatchDemo>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            MaterialPatchShowcase[] showcases = UnityEngine.Object.FindObjectsByType<MaterialPatchShowcase>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (demos.Length != 1 || showcases.Length != 1)
                throw new InvalidOperationException($"expected one MaterialPatchDemo and one MaterialPatchShowcase, found {demos.Length} and {showcases.Length}");
            MaterialPatchDemo demo = demos[0];
            MaterialPatchShowcase showcase = showcases[0];

            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            StartPatch(demo);
            var update = (Action)Delegate.CreateDelegate(typeof(Action), showcase, typeof(MaterialPatchShowcase).GetMethod("Update", flags));
            var late = (Action)Delegate.CreateDelegate(typeof(Action), demo, typeof(MaterialPatchDemo).GetMethod("LateUpdate", flags));

            showcase.SetFeatureBlend(0f);
            update();
            Require(!demo.DrawTerrain && demo.Overlay != null && demo.Overlay.GetFloat("_StagingOpacity") == 1f, "blend 0: staging pass only, opacity 1");
            showcase.SetFeatureBlend(0.25f);
            update();
            Require(demo.DrawTerrain && demo.Overlay != null && Mathf.Abs(demo.Overlay.GetFloat("_StagingOpacity") - 0.75f) <= 1e-6f, "blend 0.25: both passes, opacity 0.75");
            showcase.SetFeatureBlend(1f);
            update();
            Require(demo.DrawTerrain && demo.Overlay == null, "blend 1: terrain material only");

            for (int i = 0; i < 10; i++)
            {
                showcase.SetFeatureBlend(i / 10f);
                update();
                late();
            }

            // Positive control: the counter must see a 1 KB allocation.
            byte[] probe = null;
            int control = CountAllocations(() => probe = new byte[1024]);
            Require(control >= 1 && probe.Length == 1024, "the GC.Alloc counter does not see new byte[1024]");

            Action run = () =>
            {
                for (int i = 0; i < 1000; i++)
                {
                    showcase.SetFeatureBlend((i % 101) / 100f);
                    update();
                    late();
                }
            };
            int allocations = CountAllocations(run);
            Require(allocations == 0, "managed allocations in 1000 blend changes and draws: " + allocations);

            Debug.Log($"[Showcase] PASS blend 0, 0.25 and 1 draw the expected passes; positive control {control} GC.Alloc sample(s); 1000 blend changes with update and draw: {allocations} GC.Alloc samples; title {showcase.ShowcaseTitle}");
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogError("[Showcase] FAIL " + e.Message);
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    /// <summary>
    /// Checks that the demo scene's live leaves are terrain-worldgen's Floating Patch: generates the leaves of the
    /// staged scene, then evaluates worldgen's own demo path (kernel SampleTerrain of the generated sampling compute,
    /// with the same seeds, positions and step) at the same 257 x 257 points and compares heights, normals, temperature
    /// and layer weights.
    /// Batch: -batchmode -executeMethod MaterialDemoBatch.CheckWorldgenMatch (exit 0 pass, 1 fail).
    /// </summary>
    public static void CheckWorldgenMatch()
    {
        int exitCode = 1;
        ComputeBuffer positionsBuffer = null, terrainBuffer = null, weightsBuffer = null;
        try
        {
            EditorSceneManager.OpenScene(MaterialDemoSceneBuilder.StagedScenePath, OpenSceneMode.Single);
            MaterialPatchDemo demo = FindOne<MaterialPatchDemo>("the staged scene");
            FixedSeedWorldgenSource seeds = FindOne<FixedSeedWorldgenSource>("the staged scene");
            QuadtreeWorldgenSource bridge = FindOne<QuadtreeWorldgenSource>("the staged scene");
            var seedsSo = new SerializedObject(seeds);
            var bridgeSo = new SerializedObject(bridge);
            UnityEngine.Object heights = seedsSo.FindProperty("heightsCompute").objectReferenceValue;
            Require(heights != null && heights == bridgeSo.FindProperty("heightsCompute").objectReferenceValue,
                "the fixed seed source must set its seeds on the compute shader the bridge dispatches");
            Require(seeds.SeedRoot == MaterialDemoSceneBuilder.SeedRoot, "seed root " + seeds.SeedRoot + ", expected " + MaterialDemoSceneBuilder.SeedRoot);
            Require(demo.HeightSource == seeds, "the patch's height source is not the fixed seed source");

            StartPatch(demo);
            LeafGrid live = ReadLeaves(demo);

            var sampling = AssetDatabase.LoadAssetAtPath<ComputeShader>(MaterialDemoSceneBuilder.SamplingComputePath);
            Require(sampling != null, "sampling compute not found: " + MaterialDemoSceneBuilder.SamplingComputePath);
            int n = live.Grid;
            int count = n * n;
            float size = demo.PatchSize;
            float step = size / (n - 1);
            var positions = new Vector2[count];
            for (int z = 0, i = 0; z < n; z++)
                for (int x = 0; x < n; x++, i++)
                    positions[i] = new Vector2(-size * 0.5f + x * step, -size * 0.5f + z * step);

            // The bindings of WorldgenPatchDemo.Dispatch in terrain-worldgen's Floating Patch demo, and the seeds of its
            // SetSeeds.
            positionsBuffer = new ComputeBuffer(count, sizeof(float) * 2);
            terrainBuffer = new ComputeBuffer(count, sizeof(float) * 4);
            weightsBuffer = new ComputeBuffer(count * 3, sizeof(float));
            positionsBuffer.SetData(positions);
            int kernel = sampling.FindKernel("SampleTerrain");
            sampling.SetBuffer(kernel, "validation_positions", positionsBuffer);
            sampling.SetBuffer(kernel, "validation_terrain", terrainBuffer);
            sampling.SetBuffer(kernel, "biome_weights_buffer", weightsBuffer);
            sampling.SetInt("validation_count", count);
            sampling.SetInt("rowLength", count);
            sampling.SetFloat("validation_texel", step);
            sampling.SetFloat("maxTerrainHeight", demo.MaxTerrainHeight);
            int root = seeds.SeedRoot;
            unchecked
            {
                sampling.SetInt("HUMIDITY_SEED", root + 11);
                sampling.SetInt("TEMPERATURE_SEED", root + 29);
                sampling.SetInt("ELEVATION_SEED", root + 47);
                sampling.SetInt("WARP_SEED", root + 59);
                sampling.SetInt("LANDFORM_SEED", root + 71);
            }
            sampling.Dispatch(kernel, (count + 63) / 64, 1, 1);
            var reference = new Vector4[count];
            var referenceWeights = new float[count * 3];
            terrainBuffer.GetData(reference);
            weightsBuffer.GetData(referenceWeights);

            float maxDh = 0f, maxDn = 0f, maxDt = 0f, maxDw = 0f;
            double sumHeight = 0;
            float minHeight = float.MaxValue, maxHeight = float.MinValue;
            var sumWeights = new double[3];
            for (int i = 0; i < count; i++)
            {
                Vector4 a = live.Terrain[i], b = reference[i];
                maxDh = Mathf.Max(maxDh, Mathf.Abs(a.w - b.w) * demo.MaxTerrainHeight);
                maxDn = Mathf.Max(maxDn, Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y)));
                maxDt = Mathf.Max(maxDt, Mathf.Abs(a.z - b.z));
                for (int w = 0; w < 3; w++)
                {
                    maxDw = Mathf.Max(maxDw, Mathf.Abs(live.Weights[i * 3 + w] - referenceWeights[i * 3 + w]));
                    sumWeights[w] += live.Weights[i * 3 + w];
                }
                float h = a.w * demo.MaxTerrainHeight;
                minHeight = Mathf.Min(minHeight, h);
                maxHeight = Mathf.Max(maxHeight, h);
                sumHeight += h;
            }

            CultureInfo c = CultureInfo.InvariantCulture;
            Debug.Log(string.Format(c, "[WorldgenMatch] points {0} maxDh {1:G4} maxDn {2:G4} maxDt {3:G4} maxDw {4:G4} edgeDup {5:G4}",
                count, maxDh, maxDn, maxDt, maxDw, live.EdgeDuplicateDifference));
            Debug.Log(string.Format(c, "[WorldgenMatch] height min {0:F1} max {1:F1} mean {2:F1} m; mean weights rock {3:F3} default {4:F3} sand {5:F3}",
                minHeight, maxHeight, sumHeight / count, sumWeights[0] / count, sumWeights[1] / count, sumWeights[2] / count));
            bool pass = count == 257 * 257 && maxDh <= 0.05f && maxDn <= 1e-3f && maxDt <= 1e-3f && maxDw <= 1e-3f && live.EdgeDuplicateDifference == 0f;
            if (pass) Debug.Log("[WorldgenMatch] PASS");
            else Debug.LogError("[WorldgenMatch] FAIL: limits are 66049 points, height 0.05 m, normal, temperature and weights 1e-3, edge duplicates 0");
            exitCode = pass ? 0 : 1;
        }
        catch (Exception e)
        {
            Debug.LogError("[WorldgenMatch] FAIL " + e.Message);
            Debug.LogException(e);
            exitCode = 1;
        }
        finally
        {
            positionsBuffer?.Release();
            terrainBuffer?.Release();
            weightsBuffer?.Release();
        }
        EditorApplication.Exit(exitCode);
    }

    /// <summary>
    /// Bakes the demo scene's live leaves into the sample's data file (layout in BakedPatchSource): writes
    /// Assets/Demo/Data/MaterialPatchTerrain.bytes, imports it, and copies the file and its .meta (and Data.meta) to
    /// Samples~/MaterialPatch/Data. Writes no other asset.
    /// Batch: -batchmode -executeMethod MaterialDemoBatch.BakeSample (exit 0 written, 1 failed).
    /// </summary>
    public static void BakeSample()
    {
        int exitCode = 1;
        try
        {
            EditorSceneManager.OpenScene(MaterialDemoSceneBuilder.StagedScenePath, OpenSceneMode.Single);
            MaterialPatchDemo demo = FindOne<MaterialPatchDemo>("the staged scene");
            Light sun = RenderSettings.sun;
            Require(sun != null, "the staged scene has no RenderSettings.sun");
            StartPatch(demo);
            LeafGrid grid = ReadLeaves(demo);
            Require(grid.EdgeDuplicateDifference == 0f, "neighbouring leaves differ on their shared edge: " + grid.EdgeDuplicateDifference);

            // The compass direction towards the sun the bridge baked the terrain shadows for.
            Vector3 toSun = -sun.transform.forward;
            Vector2 sunXZ = new Vector2(toSun.x, toSun.z).normalized;

            int n = grid.Grid;
            int count = n * n;
            byte[] bytes;
            using (var stream = new MemoryStream(BakedPatchSource.HeaderWords * 4 + count * BakedPatchSource.WordsPerPoint * 4))
            using (var writer = new BinaryWriter(stream))
            {
                writer.Write(BakedPatchSource.Magic);
                writer.Write((uint)n);
                writer.Write((float)demo.PatchSize);
                writer.Write(demo.MaxTerrainHeight);
                writer.Write(sunXZ.x);
                writer.Write(sunXZ.y);
                for (int i = 0; i < count; i++)
                {
                    Vector4 t = grid.Terrain[i];
                    writer.Write(t.w);
                    writer.Write(Pack(Mathf.FloatToHalf(t.x), Mathf.FloatToHalf(t.y)));
                    writer.Write(Pack(Mathf.FloatToHalf(t.z), grid.MaskBits[i * 2]));
                    writer.Write(Pack(grid.MaskBits[i * 2 + 1], Mathf.FloatToHalf(grid.Weights[i * 3])));
                    writer.Write(Pack(Mathf.FloatToHalf(grid.Weights[i * 3 + 1]), Mathf.FloatToHalf(grid.Weights[i * 3 + 2])));
                }
                writer.Flush();
                bytes = stream.ToArray();
            }
            Require(BitConverter.IsLittleEndian, "the bake writes little endian words");

            string path = MaterialDemoSceneBuilder.BakedTerrainPath;
            string folder = Path.GetDirectoryName(path).Replace('\\', '/');
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder(Path.GetDirectoryName(folder).Replace('\\', '/'), Path.GetFileName(folder));
            File.WriteAllBytes(path, bytes);
            AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
            Require(AssetDatabase.LoadAssetAtPath<TextAsset>(path) != null, "the baked file did not import as a TextAsset");

            string sampleFolder = Path.GetDirectoryName(MaterialDemoSceneBuilder.SampleScenePath).Replace('\\', '/') + "/Data";
            Directory.CreateDirectory(sampleFolder);
            File.Copy(path, sampleFolder + "/" + Path.GetFileName(path), true);
            File.Copy(path + ".meta", sampleFolder + "/" + Path.GetFileName(path) + ".meta", true);
            File.Copy(folder + ".meta", sampleFolder + ".meta", true);

            Debug.Log($"[Bake] wrote {path} and {sampleFolder}: {bytes.Length} bytes, grid {n}, sun xz ({sunXZ.x.ToString("R", CultureInfo.InvariantCulture)}, {sunXZ.y.ToString("R", CultureInfo.InvariantCulture)}), SHA-256 {Sha256(bytes)}");
            exitCode = 0;
        }
        catch (Exception e)
        {
            Debug.LogError("[Bake] FAIL " + e.Message);
            Debug.LogException(e);
            exitCode = 1;
        }
        EditorApplication.Exit(exitCode);
    }

    /// <summary>
    /// Checks the sample's baked file and that the sample draws the demo's terrain: the header of
    /// Samples~/MaterialPatch/Data/MaterialPatchTerrain.bytes (magic, 257 points, 8000 m, 3500 m, length) and equal bytes
    /// to the Assets/Demo copy; then the leaves the sample scene's BakedPatchSource fills against the demo scene's live
    /// leaves: heights, gully mask and sun horizon exactly equal, normals, temperature and weights within 1e-3.
    /// Batch: -batchmode -executeMethod MaterialDemoBatch.CheckBake (exit 0 pass, 1 fail).
    /// </summary>
    public static void CheckBake()
    {
        int exitCode = 1;
        try
        {
            string samplePath = Path.GetDirectoryName(MaterialDemoSceneBuilder.SampleScenePath).Replace('\\', '/') + "/Data/MaterialPatchTerrain.bytes";
            byte[] sample = File.ReadAllBytes(samplePath);
            byte[] demoCopy = File.ReadAllBytes(MaterialDemoSceneBuilder.BakedTerrainPath);
            Require(sample.Length == 1321004, "sample file length " + sample.Length + ", expected 1321004");
            Require(BitConverter.ToUInt32(sample, 0) == BakedPatchSource.Magic, "sample file magic");
            Require(BitConverter.ToUInt32(sample, 4) == 257, "sample file grid " + BitConverter.ToUInt32(sample, 4));
            Require(BitConverter.ToSingle(sample, 8) == 8000f, "sample file patch size " + BitConverter.ToSingle(sample, 8));
            Require(BitConverter.ToSingle(sample, 12) == 3500f, "sample file height " + BitConverter.ToSingle(sample, 12));
            Require(Sha256(sample) == Sha256(demoCopy), "the sample's file differs from Assets/Demo/Data/MaterialPatchTerrain.bytes");

            Directory.CreateDirectory(CheckFolder);
            string sceneCopy = CheckFolder + "/MaterialPatch.unity";
            File.Copy(SampleSceneSource, sceneCopy, true);
            File.Copy(SampleSceneSource + ".meta", sceneCopy + ".meta", true);
            AssetDatabase.ImportAsset(sceneCopy, ImportAssetOptions.ForceSynchronousImport);
            EditorSceneManager.OpenScene(sceneCopy, OpenSceneMode.Single);
            MaterialPatchDemo sampleDemo = FindOne<MaterialPatchDemo>("the sample scene");
            Require(sampleDemo.HeightSource is BakedPatchSource, "the sample's height source is not a BakedPatchSource");
            StartPatch(sampleDemo);
            LeafGrid baked = ReadLeaves(sampleDemo);

            EditorSceneManager.OpenScene(MaterialDemoSceneBuilder.StagedScenePath, OpenSceneMode.Single);
            MaterialPatchDemo liveDemo = FindOne<MaterialPatchDemo>("the staged scene");
            StartPatch(liveDemo);
            LeafGrid live = ReadLeaves(liveDemo);
            Require(baked.Grid == live.Grid, "grid sizes differ");

            int count = live.Grid * live.Grid;
            int heightDiffs = 0, maskDiffs = 0;
            float maxDn = 0f, maxDt = 0f, maxDw = 0f;
            for (int i = 0; i < count; i++)
            {
                Vector4 a = baked.Terrain[i], b = live.Terrain[i];
                if (BitConverter.SingleToInt32Bits(a.w) != BitConverter.SingleToInt32Bits(b.w)) heightDiffs++;
                if (baked.MaskBits[i * 2] != live.MaskBits[i * 2] || baked.MaskBits[i * 2 + 1] != live.MaskBits[i * 2 + 1]) maskDiffs++;
                maxDn = Mathf.Max(maxDn, Mathf.Max(Mathf.Abs(a.x - b.x), Mathf.Abs(a.y - b.y)));
                maxDt = Mathf.Max(maxDt, Mathf.Abs(a.z - b.z));
                for (int w = 0; w < 3; w++) maxDw = Mathf.Max(maxDw, Mathf.Abs(baked.Weights[i * 3 + w] - live.Weights[i * 3 + w]));
            }
            CultureInfo c = CultureInfo.InvariantCulture;
            Debug.Log(string.Format(c, "[BakeCheck] points {0} bytes {1} heightDiffs {2} maskHorizonDiffs {3} maxDn {4:G4} maxDt {5:G4} maxDw {6:G4} edgeDup {7:G4}",
                count, sample.Length, heightDiffs, maskDiffs, maxDn, maxDt, maxDw, baked.EdgeDuplicateDifference));
            bool pass = heightDiffs == 0 && maskDiffs == 0 && maxDn <= 1e-3f && maxDt <= 1e-3f && maxDw <= 1e-3f && baked.EdgeDuplicateDifference == 0f;
            if (pass) Debug.Log("[BakeCheck] PASS");
            else Debug.LogError("[BakeCheck] FAIL: heights, mask and horizon must be equal, normal, temperature and weights within 1e-3");
            exitCode = pass ? 0 : 1;
        }
        catch (Exception e)
        {
            Debug.LogError("[BakeCheck] FAIL " + e.Message);
            Debug.LogException(e);
            exitCode = 1;
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(CheckFolder);
        }
        EditorApplication.Exit(exitCode);
    }

    /// <summary>The patch's leaves as one grid of points, rows south to north (z), x fastest.</summary>
    private sealed class LeafGrid
    {
        public int Grid;
        public Vector4[] Terrain;     // normal.x, normal.z, temperature, height / maxTerrainHeight
        public ushort[] MaskBits;     // gully mask and sun horizon, half float bits as stored
        public float[] Mask;          // the same as floats
        public float[] Weights;       // three per point, in the material's layer order
        public float EdgeDuplicateDifference; // largest difference between edge texels neighbouring leaves share
    }

    /// <summary>
    /// Starts the patch of the open scene without Play mode: wakes every SeedManager (only when none is active), runs
    /// MaterialPatchDemo.Start, waits for the wall readback and runs LateUpdate once, then requires IsReady.
    /// </summary>
    private static void StartPatch(MaterialPatchDemo demo)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
        if (SeedManager.Instance == null)
        {
            foreach (SeedManager manager in UnityEngine.Object.FindObjectsByType<SeedManager>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                typeof(SeedManager).GetMethod("Awake", flags).Invoke(manager, null);
        }
        typeof(MaterialPatchDemo).GetMethod("Start", flags).Invoke(demo, null);
        AsyncGPUReadback.WaitAllRequests();
        typeof(MaterialPatchDemo).GetMethod("LateUpdate", flags).Invoke(demo, null);
        Require(demo.IsReady, "the patch is not ready after Start, the wall readback and LateUpdate");
    }

    /// <summary>Reads the patch's leaves back and assembles them into one grid with MaterialPatchDemo.LeafCell.</summary>
    private static LeafGrid ReadLeaves(MaterialPatchDemo demo)
    {
        TerrainLeafResources leaves = demo.Leaves;
        Require(leaves != null && leaves.SurfaceMask != null && leaves.LayerWeights != null && leaves.LayerWeightCount == 3,
            "the patch has no surface mask or three layer weights");
        int row = leaves.RowLength;
        int plane = leaves.PlaneSize;
        int leafCount = demo.LeafCount;
        int n = (1 << demo.LeafLevel) * plane + 1;

        AsyncGPUReadbackRequest terrainRequest = AsyncGPUReadback.Request(leaves.HeightNormal, 0, 0, row, 0, row, 0, leafCount, TextureFormat.RGBAFloat);
        AsyncGPUReadbackRequest maskRequest = AsyncGPUReadback.Request(leaves.SurfaceMask, 0, 0, row, 0, row, 0, leafCount, TextureFormat.RGHalf);
        terrainRequest.WaitForCompletion();
        maskRequest.WaitForCompletion();
        Require(!terrainRequest.hasError && !maskRequest.hasError, "leaf readback failed");
        var weights = new float[row * row * 3 * leafCount];
        leaves.LayerWeights.GetData(weights);

        var grid = new LeafGrid
        {
            Grid = n,
            Terrain = new Vector4[n * n],
            MaskBits = new ushort[n * n * 2],
            Mask = new float[n * n * 2],
            Weights = new float[n * n * 3],
        };
        var filled = new bool[n * n];
        float duplicate = 0f;
        for (int leaf = 0; leaf < leafCount; leaf++)
        {
            Vector2Int cell = MaterialPatchDemo.LeafCell(leaf, demo.LeafLevel);
            var terrain = terrainRequest.GetData<Vector4>(leaf);
            var mask = maskRequest.GetData<ushort>(leaf);
            for (int tz = 0; tz < row; tz++)
                for (int tx = 0; tx < row; tx++)
                {
                    int t = tz * row + tx;
                    int g = (cell.y * plane + tz) * n + cell.x * plane + tx;
                    Vector4 value = terrain[t];
                    ushort m0 = mask[t * 2], m1 = mask[t * 2 + 1];
                    int w = TerrainLeafLayout.LayerWeightIndex(tx, tz, leaf, 0, row, 3);
                    if (filled[g])
                    {
                        Vector4 d = value - grid.Terrain[g];
                        duplicate = Mathf.Max(duplicate, Mathf.Max(Mathf.Max(Mathf.Abs(d.x), Mathf.Abs(d.y)), Mathf.Max(Mathf.Abs(d.z), Mathf.Abs(d.w))));
                        if (m0 != grid.MaskBits[g * 2] || m1 != grid.MaskBits[g * 2 + 1])
                            duplicate = Mathf.Max(duplicate, Mathf.Max(Mathf.Abs(Mathf.HalfToFloat(m0) - grid.Mask[g * 2]), Mathf.Abs(Mathf.HalfToFloat(m1) - grid.Mask[g * 2 + 1])));
                        for (int k = 0; k < 3; k++) duplicate = Mathf.Max(duplicate, Mathf.Abs(weights[w + k] - grid.Weights[g * 3 + k]));
                        continue;
                    }
                    filled[g] = true;
                    grid.Terrain[g] = value;
                    grid.MaskBits[g * 2] = m0;
                    grid.MaskBits[g * 2 + 1] = m1;
                    grid.Mask[g * 2] = Mathf.HalfToFloat(m0);
                    grid.Mask[g * 2 + 1] = Mathf.HalfToFloat(m1);
                    for (int k = 0; k < 3; k++) grid.Weights[g * 3 + k] = weights[w + k];
                }
        }
        Require(Array.TrueForAll(filled, f => f), "some grid points have no leaf texel");
        grid.EdgeDuplicateDifference = duplicate;
        return grid;
    }

    private static T FindOne<T>(string where) where T : UnityEngine.Object
    {
        T[] found = UnityEngine.Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        if (found.Length != 1) throw new InvalidOperationException($"expected one {typeof(T).Name} in {where}, found {found.Length}");
        return found[0];
    }

    private static uint Pack(ushort low, ushort high) => low | ((uint)high << 16);

    private static string Sha256(byte[] bytes)
    {
        using (var sha = System.Security.Cryptography.SHA256.Create())
            return BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-", "").ToLowerInvariant();
    }

    // Managed allocations on this thread, counted with the profiler's GC.Alloc marker.
    private static int CountAllocations(Action action)
    {
        UnityEngine.Profiling.Recorder recorder = UnityEngine.Profiling.Recorder.Get("GC.Alloc");
        recorder.enabled = false;
        recorder.FilterToCurrentThread();
        recorder.enabled = true;
        action();
        recorder.enabled = false;
        int count = recorder.sampleBlockCount;
        recorder.CollectFromAllThreads();
        return count;
    }

    private static void Require(bool condition, string what)
    {
        if (!condition) throw new InvalidOperationException(what);
    }

    private static void CompareLook(string label, DemoLook look, TerrainStagingProfile profile, List<string> differences, ref int equal)
    {
        const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        foreach (FieldInfo field in typeof(TerrainStagingProfile).GetFields(BindingFlags.Instance | BindingFlags.Public))
        {
            if (field.Name == "heroPose" || Array.IndexOf(MaterialDemoSceneBuilder.CaptureFields, field.Name) >= 0) continue;
            FieldInfo mirror = typeof(DemoLook).GetField(field.Name, flags);
            if (mirror == null)
            {
                differences.Add($"{label}: DemoLook has no field {field.Name}");
                continue;
            }
            object expected = field.GetValue(profile), actual = mirror.GetValue(look);
            Count(label + "." + field.Name, Equals(expected, actual), expected, actual, differences, ref equal);
        }
        StagingPose hero = profile.heroPose;
        Count(label + ".heroYawDegrees", look.heroYawDegrees == hero.yawDegrees, hero.yawDegrees, look.heroYawDegrees, differences, ref equal);
        Count(label + ".heroPitchDegrees", look.heroPitchDegrees == hero.pitchDegrees, hero.pitchDegrees, look.heroPitchDegrees, differences, ref equal);
        Count(label + ".heroDistanceInSubjectSizes", look.heroDistanceInSubjectSizes == hero.distanceInSubjectSizes, hero.distanceInSubjectSizes, look.heroDistanceInSubjectSizes, differences, ref equal);
        Count(label + ".heroTargetHeightInSubjectSizes", look.heroTargetHeightInSubjectSizes == hero.targetHeightInSubjectSizes, hero.targetHeightInSubjectSizes, look.heroTargetHeightInSubjectSizes, differences, ref equal);
    }

    private static void Count(string name, bool same, object expected, object actual, List<string> differences, ref int equal)
    {
        if (same) equal++;
        else differences.Add($"{name}: expected {expected}, found {actual}");
    }
}
