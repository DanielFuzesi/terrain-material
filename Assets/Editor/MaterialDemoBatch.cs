using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using DanielFuzesi.Terrain.Material.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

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
    /// Relief of the patch shape (MaterialPatchShape, the C# mirror of MaterialPatch.compute) under the staging sun.
    /// Batch: -batchmode -executeMethod MaterialDemoBatch.CheckShape (exit 0 pass, 1 fail).
    /// </summary>
    public static void CheckShape()
    {
        try
        {
            var profile = AssetDatabase.LoadAssetAtPath<TerrainStagingProfile>(MaterialDemoSceneBuilder.ProfilePath);
            if (profile == null) throw new InvalidOperationException("staging profile not found");
            Vector3 toSun = -(Quaternion.Euler(profile.sunEuler) * Vector3.forward);
            var dunes = new List<float>();
            var face = new List<float>();
            var grass = new List<float>();
            float dunesSlope = 0f, faceSlope = 0f, grassSlope = 0f;
            float top = float.MinValue;
            for (int i = -255; i <= 255; i += 2)
            {
                for (int j = -255; j <= 255; j += 2)
                {
                    var p = new Vector2(i, j);
                    float h = MaterialPatchShape.Height(p);
                    top = Mathf.Max(top, h);
                    float gx = MaterialPatchShape.Height(p - Vector2.right) - MaterialPatchShape.Height(p + Vector2.right);
                    float gz = MaterialPatchShape.Height(p - Vector2.up) - MaterialPatchShape.Height(p + Vector2.up);
                    Vector3 n = new Vector3(gx, 2f, gz).normalized;
                    float ndl = Mathf.Max(0f, Vector3.Dot(n, toSun));
                    float slope = Mathf.Acos(Mathf.Clamp(n.y, -1f, 1f)) * Mathf.Rad2Deg;
                    float dry = MaterialPatchShape.Dryness(p);
                    float edge = Mathf.Abs(MaterialPatchShape.EscarpmentEdge(p));
                    float dome = MaterialPatchShape.MassifBase(p);
                    if (edge < 9f && dome < 20f)
                    {
                        face.Add(ndl);
                        faceSlope = Mathf.Max(faceSlope, slope);
                    }
                    else if (dry > 0.5f && edge > 15f && dome < 10f)
                    {
                        dunes.Add(ndl);
                        dunesSlope = Mathf.Max(dunesSlope, slope);
                    }
                    else if (dry < 0.05f && edge > 15f && dome < 10f)
                    {
                        grass.Add(ndl);
                        grassSlope = Mathf.Max(grassSlope, slope);
                    }
                }
            }
            float dunesSpread = Spread(dunes), faceSpread = Spread(face), grassSpread = Spread(grass);
            CultureInfo c = CultureInfo.InvariantCulture;
            Debug.Log(string.Format(c,
                "[PatchShape] top {0:F1} m; dunes n {1} spread {2:F3} max slope {3:F1}; face n {4} spread {5:F3} max slope {6:F1}; grass n {7} spread {8:F3} max slope {9:F1}",
                top, dunes.Count, dunesSpread, dunesSlope, face.Count, faceSpread, faceSlope, grass.Count, grassSpread, grassSlope));
            bool pass = top < 240f && dunesSlope < 28f && grassSlope < 29f
                && dunesSpread >= 0.40f && faceSpread >= 0.45f && grassSpread >= 0.20f;
            if (!pass) Debug.LogError("[PatchShape] FAIL: limits are top < 240, dune slope < 28, grass slope < 29, spreads at least 0.40, 0.45, 0.20");
            EditorApplication.Exit(pass ? 0 : 1);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    // 95th minus 5th percentile.
    private static float Spread(List<float> values)
    {
        if (values.Count == 0) throw new InvalidOperationException("empty region");
        values.Sort();
        return values[(int)(0.95f * values.Count)] - values[(int)(0.05f * values.Count)];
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
            typeof(MaterialPatchDemo).GetMethod("Start", flags).Invoke(demo, null);
            if (!demo.IsReady) throw new InvalidOperationException("the patch is not ready after Start");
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
