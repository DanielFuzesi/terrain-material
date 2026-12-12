using System;
using System.IO;
using DanielFuzesi.Terrain.Material.Samples;
using DanielFuzesi.Terrain.Staging;
using DanielFuzesi.Terrain.Worldgen;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the Material Patch demo: texture import settings, the patch and side materials and the demo scene
/// (Assets/DemoStaged/MaterialPatchStaged.unity, the shared staging rig), whose patch is generated live by Terrain
/// Worldgen with the seeds and settings of terrain-worldgen's Floating Patch demo. The package sample's scene
/// (Samples~/MaterialPatch/MaterialPatch.unity) is kept as a file, updated by UpdateSampleScene and checked by
/// MaterialDemoBatch.CheckSampleBake. Never writes into Assets/TerrainStaging.
/// Batch: -batchmode -executeMethod MaterialDemoSceneBuilder.Build
/// </summary>
public static class MaterialDemoSceneBuilder
{
    private const string ShaderPath = "Packages/com.danielfuzesi.terrain.material/Shaders/Terrain/ProceduralTerrain.shader";
    private const string SidesShaderPath = "Assets/Demo/Shaders/PatchSides.shader";
    private const string TexturesPath = "Assets/Demo/Textures";
    private const string TerrainMaterialPath = "Assets/Demo/Materials/MaterialPatchTerrain.mat";
    private const string SidesMaterialPath = "Assets/Demo/Materials/PatchSides.mat";
    public const string HeightsComputePath = "Assets/DemoWorldgen/Generated/TerrainHeights.compute";
    public const string SamplingComputePath = "Assets/DemoWorldgen/Generated/TerrainNoiseSampling.compute";
    public const string BakedComputePath = "Assets/Demo/Shaders/BakedPatch.compute";
    public const string BakedTerrainPath = "Assets/Demo/Data/MaterialPatchTerrain.bytes";
    public const string SampleScenePath = "Packages/com.danielfuzesi.terrain.material/Samples~/MaterialPatch/MaterialPatch.unity";
    private const string SampleUpdateFolder = "Assets/__SampleSceneUpdate";
    private const string StagingColoursShaderPath = "Assets/DemoTools/MaterialPatchStagingColours.shader";
    public const string StagedScenePath = "Assets/DemoStaged/MaterialPatchStaged.unity";
    public const string ProfilePath = "Assets/TerrainStaging/TerrainStaging.asset";
    private const string RigPath = "Assets/TerrainStaging/StagingRig.prefab";

    // The patch of terrain-worldgen's Floating Patch demo: 8 km wide, 257 x 257 points (leaf level 2, 64 quads per
    // leaf, 31.25 m texels), heights up to 3500 m, seed root 104729.
    public const float PatchSize = 8000f;
    public const int LeafLevel = 2;
    public const float MaxTerrainHeight = 3500f;
    // Haze distance: the old 512 m demo's 4000 m scaled to 8 km, so the hero pose stays below the haze start.
    public const float CoveredDistance = 62500f;
    public const float BaseDepth = 450f;
    public const float ShadowReach = 6000f;
    public const int SeedRoot = 104729;

    // Scene values of the demo: the patch is drawn in world space, so the orbit camera turns instead of the patch.
    public const float SubjectSize = PatchSize;
    public const bool FrameCamera = true;
    public const bool RotateSubject = false;

    // Staging profile fields a demo does not carry (capture only).
    public static readonly string[] CaptureFields = { "captureWidth", "captureHeight", "captureWarmupFrames", "capturePoses", "squareFieldOfView" };

    private static readonly string[] Sets = { "Rock030", "Grass004", "Ground080" };
    private static readonly string[] Layers = { "Mountain", "Plains", "Desert" };
    private static readonly float[] Tiling = { 50f, 70f, 60f };
    // Demo-only lighter tints (above 1 brightens the CC0 albedo), so the patch sits in the same light pastel range as
    // the other terrain demos. The textures themselves are unchanged.
    private static readonly Color[] DemoTints = { new Color(1.3f, 1.3f, 1.3f, 1f), new Color(1.3f, 1.3f, 1.3f, 1f), new Color(1.1f, 1.1f, 1.1f, 1f) };

    public static void Build()
    {
        try
        {
            BuildAll();
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    private static void BuildAll()
    {
        var profile = AssetDatabase.LoadAssetAtPath<TerrainStagingProfile>(ProfilePath);
        if (profile == null) throw new InvalidOperationException("staging profile not found: " + ProfilePath);

        // 1. Texture import settings (those of the game's terrain textures).
        foreach (string set in Sets)
        {
            Import($"{TexturesPath}/{set}/{set}_1K-JPG_Color.jpg", TextureImporterType.Default, true, FilterMode.Trilinear);
            Import($"{TexturesPath}/{set}/{set}_1K-JPG_NormalGL.jpg", TextureImporterType.NormalMap, false, FilterMode.Bilinear);
            Import($"{TexturesPath}/{set}/{set}_1K-JPG_Displacement.jpg", TextureImporterType.Default, false, FilterMode.Trilinear);
        }

        // 2. Patch material: every property at the shader default except these.
        EnsureFolder("Assets/Demo", "Materials");
        var shader = AssetDatabase.LoadAssetAtPath<Shader>(ShaderPath);
        if (shader == null) throw new InvalidOperationException("shader not found: " + ShaderPath);
        var terrain = new Material(shader) { name = "MaterialPatchTerrain" };
        for (int i = 0; i < Sets.Length; i++)
        {
            string layer = Layers[i], set = Sets[i];
            terrain.SetTexture($"_{layer}Tex", Load<Texture2D>($"{TexturesPath}/{set}/{set}_1K-JPG_Color.jpg"));
            terrain.SetTexture($"_{layer}Normal", Load<Texture2D>($"{TexturesPath}/{set}/{set}_1K-JPG_NormalGL.jpg"));
            terrain.SetTexture($"_{layer}Height", Load<Texture2D>($"{TexturesPath}/{set}/{set}_1K-JPG_Displacement.jpg"));
            terrain.SetTextureScale($"_{layer}Tex", new Vector2(Tiling[i], Tiling[i]));
            terrain.SetColor($"_{layer}Tint", DemoTints[i]);
            terrain.SetFloat($"_{layer}HeightScale", 0.0006f);
            terrain.SetFloat($"_{layer}Smoothness", 0.1f);
        }
        terrain.SetFloat("_ParallaxFadeStart", 150f);
        terrain.SetFloat("_ParallaxFadeEnd", 250f);
        terrain.SetFloat("_TextureWorldSize", 1000f);
        terrain.SetFloat("_TilingVariationCells", 1.5f);
        // Snow on the cold high ground only: at -0.6, and faintly still at -0.8, the cold lowland near the south-west
        // corner of the 8 km patch showed an isolated snow field.
        terrain.SetFloat("_SnowTemperature", -0.84f);
        // Darker snow than the shader default (0.9, 0.92, 0.95), slight blue kept: in the staging light the default clipped
        // to white on the summit plateau and hid its ridges.
        terrain.SetColor("_SnowColor", new Color(0.70f, 0.72f, 0.75f, 1f));
        // The staging sun shines from the north-west (towards the sun xz (-0.766, 0.643)): 310 degrees from +Z towards +X.
        terrain.SetFloat("_SnowSunAzimuth", 310f);
        terrain.SetColor("_ShadeColor", new Color(0.30f, 0.36f, 0.46f, 1f));
        terrain.SetColor("_SunHazeColor", new Color(0.25f, 0.20f, 0.15f, 1f));
        terrain.SetFloat("_HorizonFadeStart", 0.6f);
        // Softer terrain shadow edges than the default 0.06.
        terrain.SetFloat("_TerrainShadowSoftness", 0.15f);
        terrain.SetFloat("_DebugMode", 0f);
        // Integer toggles: the inspector reads these ints, the keywords below switch the shader variants.
        terrain.SetInteger("_USE_PARALLAX_MAPPING", 1);
        terrain.SetInteger("_USE_TRIPLANAR_MAPPING", 1);
        terrain.shaderKeywords = new[] { "_DEBUGMODE_OFF", "_USE_PARALLAX_MAPPING_ON", "_USE_TRIPLANAR_MAPPING_ON" };
        terrain = SaveMaterial(terrain, TerrainMaterialPath);

        // 3. Side material: the demo wall shader, staging side colour and shading (the shader reads the staging globals).
        var sidesMaterial = new Material(Load<Shader>(SidesShaderPath)) { name = "PatchSides" };
        SaveMaterial(sidesMaterial, SidesMaterialPath);
        AssetDatabase.SaveAssets();

        // Opening a new scene unloads assets held only by a local variable, so the scene loads them again.
        BuildStagedScene();

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StagedScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[MaterialDemoBuilder] built " + StagedScenePath);
    }

    // The repository's capture scene: the shared staging rig frames and lights the patch.
    private static void BuildStagedScene()
    {
        EnsureFolder("Assets", "DemoStaged");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var profile = Load<TerrainStagingProfile>(ProfilePath);
        var rigObject = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(RigPath), scene);
        var rig = rigObject.GetComponent<StagingRig>();
        Camera camera = rig.GetComponentInChildren<Camera>();
        Light sun = rig.GetComponentInChildren<Light>();

        GameObject patchObject = CreatePatch(camera);
        // The patch is drawn in world space, so the rig cannot turn it: the camera circles instead.
        rig.Configure(profile, camera, sun, patchObject.transform, SubjectSize, FrameCamera, RotateSubject);
        rig.Apply();
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig);
        // The worldgen bridge reads the sun direction for the terrain shadows from RenderSettings.sun.
        RenderSettings.sun = sun;

        var orbit = camera.gameObject.AddComponent<PatchOrbitCamera>();
        ConfigureOrbit(orbit, profile);
        var source = patchObject.AddComponent<MaterialPatchCaptureSource>();
        var so = new SerializedObject(source);
        so.FindProperty("patch").objectReferenceValue = patchObject.GetComponent<MaterialPatchDemo>();
        so.FindProperty("orbit").objectReferenceValue = orbit;
        so.FindProperty("viewCamera").objectReferenceValue = camera;
        so.FindProperty("seeds").objectReferenceValue = patchObject.GetComponent<FixedSeedWorldgenSource>();
        so.ApplyModifiedPropertiesWithoutUndo();
        AddShowcaseTarget(patchObject);

        RenderSettings.fogColor = profile.backgroundColour;
        if (!EditorSceneManager.SaveScene(scene, StagedScenePath)) throw new InvalidOperationException("could not save " + StagedScenePath);
    }

    /// <summary>
    /// Adds the showcase target, staging colours to the full material, to the patch object if it is missing, and sets
    /// its references.
    /// </summary>
    public static void AddShowcaseTarget(GameObject patchObject)
    {
        var demo = patchObject.GetComponent<MaterialPatchDemo>();
        if (demo == null) throw new InvalidOperationException("no MaterialPatchDemo on " + patchObject.name);
        var showcase = patchObject.GetComponent<MaterialPatchShowcase>();
        if (showcase == null) showcase = patchObject.AddComponent<MaterialPatchShowcase>();
        var so = new SerializedObject(showcase);
        so.FindProperty("patch").objectReferenceValue = demo;
        so.FindProperty("stagingShader").objectReferenceValue = Load<Shader>(StagingColoursShaderPath);
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// Adds the showcase target to the saved demo scene without rebuilding anything else.
    /// Batch: -batchmode -executeMethod MaterialDemoSceneBuilder.AddShowcase
    /// </summary>
    public static void AddShowcase()
    {
        try
        {
            Scene scene = EditorSceneManager.OpenScene(StagedScenePath, OpenSceneMode.Single);
            MaterialPatchDemo[] demos = Object.FindObjectsByType<MaterialPatchDemo>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (demos.Length != 1) throw new InvalidOperationException("expected one MaterialPatchDemo in " + StagedScenePath + ", found " + demos.Length);
            AddShowcaseTarget(demos[0].gameObject);
            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("could not save " + StagedScenePath);
            EditorApplication.Exit(0);
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            EditorApplication.Exit(1);
        }
    }

    private static GameObject CreatePatch(Camera camera)
    {
        var terrain = Load<Material>(TerrainMaterialPath);
        var sidesMaterial = Load<Material>(SidesMaterialPath);
        var heights = Load<ComputeShader>(HeightsComputePath);
        var patchObject = new GameObject("Material Patch");
        var demo = patchObject.AddComponent<MaterialPatchDemo>();

        // Height source: the worldgen bridge with the Floating Patch demo's seeds. The SeedManager sits on a child, so
        // it is not moved to DontDestroyOnLoad.
        var seedObject = new GameObject("Seed Manager");
        seedObject.transform.SetParent(patchObject.transform, false);
        seedObject.AddComponent<SeedManager>();
        var worldgen = patchObject.AddComponent<QuadtreeWorldgenSource>();
        var worldgenSo = new SerializedObject(worldgen);
        worldgenSo.FindProperty("heightsCompute").objectReferenceValue = heights;
        worldgenSo.FindProperty("shadowReach").floatValue = ShadowReach;
        worldgenSo.ApplyModifiedPropertiesWithoutUndo();
        var fixedSeeds = patchObject.AddComponent<FixedSeedWorldgenSource>();
        var seedsSo = new SerializedObject(fixedSeeds);
        seedsSo.FindProperty("worldgen").objectReferenceValue = worldgen;
        seedsSo.FindProperty("heightsCompute").objectReferenceValue = heights;
        seedsSo.FindProperty("seedRoot").intValue = SeedRoot;
        seedsSo.ApplyModifiedPropertiesWithoutUndo();

        var sidesObject = new GameObject("Patch Sides");
        sidesObject.transform.SetParent(patchObject.transform, false);
        var filter = sidesObject.AddComponent<MeshFilter>();
        var renderer = sidesObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = sidesMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        var so = new SerializedObject(demo);
        so.FindProperty("terrainMaterial").objectReferenceValue = terrain;
        so.FindProperty("heightSource").objectReferenceValue = fixedSeeds;
        so.FindProperty("viewCamera").objectReferenceValue = camera;
        so.FindProperty("sides").objectReferenceValue = filter;
        SetPatchValues(so);
        so.ApplyModifiedPropertiesWithoutUndo();
        return patchObject;
    }

    // The patch values shared by the demo scene and the sample scene.
    private static void SetPatchValues(SerializedObject demo)
    {
        demo.FindProperty("patchSize").intValue = (int)PatchSize;
        demo.FindProperty("leafLevel").intValue = LeafLevel;
        demo.FindProperty("maxTerrainHeight").floatValue = MaxTerrainHeight;
        demo.FindProperty("coveredDistance").floatValue = CoveredDistance;
        demo.FindProperty("baseDepth").floatValue = BaseDepth;
    }

    /// <summary>
    /// Updates the package sample's scene for the baked patch: the patch values of the demo scene, a BakedPatchSource
    /// with the baked data as the height source, the framing for an 8 km patch and the orbit at the staging hero pose.
    /// The sample scene is not imported in this project, so this edits a temporary imported copy (its scripts and
    /// assets resolve to the twins in Assets/Demo, which share their GUIDs) and copies the saved scene back over the
    /// sample's; the sample's .meta is kept.
    /// Batch: -batchmode -executeMethod MaterialDemoSceneBuilder.UpdateSampleScene (exit 0 done, 1 failed).
    /// </summary>
    public static void UpdateSampleScene()
    {
        int exitCode = 1;
        try
        {
            Directory.CreateDirectory(SampleUpdateFolder);
            string sceneCopy = SampleUpdateFolder + "/MaterialPatch.unity";
            File.Copy(SampleScenePath, sceneCopy, true);
            File.Copy(SampleScenePath + ".meta", sceneCopy + ".meta", true);
            AssetDatabase.ImportAsset(sceneCopy, ImportAssetOptions.ForceSynchronousImport);
            Scene scene = EditorSceneManager.OpenScene(sceneCopy, OpenSceneMode.Single);
            var profile = Load<TerrainStagingProfile>(ProfilePath);

            MaterialPatchDemo[] demos = Object.FindObjectsByType<MaterialPatchDemo>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (demos.Length != 1) throw new InvalidOperationException("expected one MaterialPatchDemo in the sample scene, found " + demos.Length);
            MaterialPatchDemo demo = demos[0];
            var baked = demo.GetComponent<BakedPatchSource>();
            if (baked == null) baked = demo.gameObject.AddComponent<BakedPatchSource>();
            var bakedSo = new SerializedObject(baked);
            bakedSo.FindProperty("bakedCompute").objectReferenceValue = Load<ComputeShader>(BakedComputePath);
            bakedSo.FindProperty("bakedTerrain").objectReferenceValue = Load<TextAsset>(BakedTerrainPath);
            bakedSo.ApplyModifiedPropertiesWithoutUndo();
            var demoSo = new SerializedObject(demo);
            demoSo.FindProperty("heightSource").objectReferenceValue = baked;
            SetPatchValues(demoSo);
            demoSo.ApplyModifiedPropertiesWithoutUndo();

            DemoLook[] looks = Object.FindObjectsByType<DemoLook>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (looks.Length != 1) throw new InvalidOperationException("expected one DemoLook in the sample scene, found " + looks.Length);
            var lookSo = new SerializedObject(looks[0]);
            lookSo.FindProperty("subjectSize").floatValue = SubjectSize;
            lookSo.FindProperty("frameCamera").boolValue = FrameCamera;
            lookSo.FindProperty("rotateSubject").boolValue = RotateSubject;
            lookSo.ApplyModifiedPropertiesWithoutUndo();

            PatchOrbitCamera[] orbits = Object.FindObjectsByType<PatchOrbitCamera>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            if (orbits.Length != 1) throw new InvalidOperationException("expected one PatchOrbitCamera in the sample scene, found " + orbits.Length);
            ConfigureOrbit(orbits[0], profile);

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene)) throw new InvalidOperationException("could not save " + sceneCopy);
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            File.Copy(sceneCopy, SampleScenePath, true);
            Debug.Log("[MaterialDemoBuilder] updated " + SampleScenePath);
            exitCode = 0;
        }
        catch (Exception e)
        {
            Debug.LogException(e);
            exitCode = 1;
        }
        finally
        {
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            AssetDatabase.DeleteAsset(SampleUpdateFolder);
        }
        EditorApplication.Exit(exitCode);
    }

    // The orbit starts at the staging hero pose and turns at the staging turntable speed.
    private static void ConfigureOrbit(PatchOrbitCamera orbit, TerrainStagingProfile profile)
    {
        StagingPose hero = profile.heroPose;
        var so = new SerializedObject(orbit);
        so.FindProperty("target").vector3Value = new Vector3(0f, hero.targetHeightInSubjectSizes * PatchSize, 0f);
        so.FindProperty("distance").floatValue = hero.distanceInSubjectSizes * PatchSize;
        so.FindProperty("pitchDegrees").floatValue = hero.pitchDegrees;
        so.FindProperty("startYawDegrees").floatValue = hero.yawDegrees;
        so.FindProperty("degreesPerSecond").floatValue = profile.turntableDegreesPerSecond;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void Import(string path, TextureImporterType type, bool sRGB, FilterMode filter)
    {
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) throw new InvalidOperationException("texture not found: " + path);
        importer.textureType = type;
        if (type == TextureImporterType.Default) importer.sRGBTexture = sRGB;
        importer.wrapMode = TextureWrapMode.Repeat;
        importer.mipmapEnabled = true;
        importer.maxTextureSize = 1024;
        importer.textureCompression = TextureImporterCompression.Compressed;
        importer.anisoLevel = 4;
        importer.filterMode = filter;
        importer.SaveAndReimport();
    }

    // Writes a fresh material, keeping the GUID of an existing asset at that path.
    private static Material SaveMaterial(Material fresh, string path)
    {
        var existing = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (existing == null)
        {
            AssetDatabase.CreateAsset(fresh, path);
            return fresh;
        }
        string name = existing.name;
        EditorUtility.CopySerialized(fresh, existing);
        existing.name = name;
        EditorUtility.SetDirty(existing);
        Object.DestroyImmediate(fresh);
        return existing;
    }

    private static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null) throw new InvalidOperationException("asset not found: " + path);
        return asset;
    }

    private static void EnsureFolder(string parent, string name)
    {
        if (!AssetDatabase.IsValidFolder(parent + "/" + name)) AssetDatabase.CreateFolder(parent, name);
    }
}
