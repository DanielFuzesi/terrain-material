using System;
using DanielFuzesi.Terrain.Material.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using Object = UnityEngine.Object;

/// <summary>
/// Builds the Material Patch demo: texture import settings, the patch and side materials, the sample scene
/// (Assets/Demo/MaterialPatch.unity, plain camera and sun, DemoLook with the staging values baked in) and the staged
/// scene (Assets/DemoStaged/MaterialPatchStaged.unity, the shared staging rig, used for captures). Never writes into
/// Assets/TerrainStaging.
/// Batch: -batchmode -executeMethod MaterialDemoSceneBuilder.Build
/// </summary>
public static class MaterialDemoSceneBuilder
{
    private const string ShaderPath = "Packages/com.danielfuzesi.terrain.material/Shaders/Terrain/ProceduralTerrain.shader";
    private const string SidesShaderPath = "Assets/Demo/Shaders/PatchSides.shader";
    private const string TexturesPath = "Assets/Demo/Textures";
    private const string TerrainMaterialPath = "Assets/Demo/Materials/MaterialPatchTerrain.mat";
    private const string SidesMaterialPath = "Assets/Demo/Materials/PatchSides.mat";
    private const string ComputePath = "Assets/Demo/Shaders/MaterialPatch.compute";
    public const string SampleScenePath = "Assets/Demo/MaterialPatch.unity";
    public const string StagedScenePath = "Assets/DemoStaged/MaterialPatchStaged.unity";
    public const string ProfilePath = "Assets/TerrainStaging/TerrainStaging.asset";
    private const string RigPath = "Assets/TerrainStaging/StagingRig.prefab";
    private const float PatchSize = 512f;

    // Scene values of the demo: the patch is drawn in world space, so the orbit camera turns instead of the patch.
    public const float SubjectSize = PatchSize;
    public const bool FrameCamera = true;
    public const bool RotateSubject = false;

    // Staging profile fields a demo does not carry (capture only).
    public static readonly string[] CaptureFields = { "captureWidth", "captureHeight", "captureWarmupFrames", "capturePoses" };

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
        terrain.SetFloat("_SlopeRockStart", 30f);
        terrain.SetFloat("_SlopeRockEnd", 42f);
        terrain.SetFloat("_SnowTemperature", -0.6f);
        terrain.SetColor("_ShadeColor", new Color(0.30f, 0.36f, 0.46f, 1f));
        terrain.SetColor("_SunHazeColor", new Color(0.25f, 0.20f, 0.15f, 1f));
        terrain.SetFloat("_HorizonFadeStart", 0.6f);
        // Softer terrain shadow edges than the default 0.06, so the shadow edges on the dunes stay smooth at 2 m texels.
        terrain.SetFloat("_TerrainShadowSoftness", 0.15f);
        terrain.SetFloat("_DebugMode", 0f);
        terrain.SetFloat("_USE_PARALLAX_MAPPING", 1f);
        terrain.SetFloat("_USE_TRIPLANAR_MAPPING", 1f);
        terrain.shaderKeywords = new[] { "_DEBUGMODE_OFF", "_USE_PARALLAX_MAPPING_ON", "_USE_TRIPLANAR_MAPPING_ON" };
        terrain = SaveMaterial(terrain, TerrainMaterialPath);

        // 3. Side material: the demo wall shader, staging side colour and shading (the shader reads the staging globals).
        var sidesMaterial = new Material(Load<Shader>(SidesShaderPath)) { name = "PatchSides" };
        SaveMaterial(sidesMaterial, SidesMaterialPath);
        AssetDatabase.SaveAssets();

        // Opening a new scene unloads assets held only by a local variable, so each scene loads them again.
        BuildSampleScene();
        BuildStagedScene();

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StagedScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[MaterialDemoBuilder] built " + SampleScenePath + " and " + StagedScenePath);
    }

    // The sample carries no staging code: a plain camera and sun, and DemoLook with the staging values.
    private static void BuildSampleScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var profile = Load<TerrainStagingProfile>(ProfilePath);

        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = cameraObject.AddComponent<Camera>();
        cameraObject.AddComponent<UniversalAdditionalCameraData>();
        var orbit = cameraObject.AddComponent<PatchOrbitCamera>();
        ConfigureOrbit(orbit, profile);

        var sunObject = new GameObject("Sun");
        var sun = sunObject.AddComponent<Light>();
        sun.type = LightType.Directional;

        GameObject patchObject = CreatePatch(camera, sun);

        var look = new GameObject("Demo Look").AddComponent<DemoLook>();
        BakeLook(look, profile, camera, sun, patchObject.transform);
        look.Apply();
        RenderSettings.fogColor = profile.backgroundColour;
        RenderSettings.sun = sun;

        if (!EditorSceneManager.SaveScene(scene, SampleScenePath)) throw new InvalidOperationException("could not save " + SampleScenePath);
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

        GameObject patchObject = CreatePatch(camera, sun);
        // The patch is drawn in world space, so the rig cannot turn it: the camera circles instead.
        rig.Configure(profile, camera, sun, patchObject.transform, SubjectSize, FrameCamera, RotateSubject);
        rig.Apply();
        PrefabUtility.RecordPrefabInstancePropertyModifications(rig);

        var orbit = camera.gameObject.AddComponent<PatchOrbitCamera>();
        ConfigureOrbit(orbit, profile);
        var source = patchObject.AddComponent<MaterialPatchCaptureSource>();
        var so = new SerializedObject(source);
        so.FindProperty("patch").objectReferenceValue = patchObject.GetComponent<MaterialPatchDemo>();
        so.FindProperty("orbit").objectReferenceValue = orbit;
        so.FindProperty("viewCamera").objectReferenceValue = camera;
        so.ApplyModifiedPropertiesWithoutUndo();

        RenderSettings.fogColor = profile.backgroundColour;
        if (!EditorSceneManager.SaveScene(scene, StagedScenePath)) throw new InvalidOperationException("could not save " + StagedScenePath);
    }

    private static GameObject CreatePatch(Camera camera, Light sun)
    {
        var terrain = Load<Material>(TerrainMaterialPath);
        var sidesMaterial = Load<Material>(SidesMaterialPath);
        var compute = Load<ComputeShader>(ComputePath);
        var patchObject = new GameObject("Material Patch");
        var demo = patchObject.AddComponent<MaterialPatchDemo>();
        var sidesObject = new GameObject("Patch Sides");
        sidesObject.transform.SetParent(patchObject.transform, false);
        var filter = sidesObject.AddComponent<MeshFilter>();
        var renderer = sidesObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = sidesMaterial;
        renderer.shadowCastingMode = ShadowCastingMode.Off;

        var so = new SerializedObject(demo);
        so.FindProperty("terrainMaterial").objectReferenceValue = terrain;
        so.FindProperty("patchCompute").objectReferenceValue = compute;
        so.FindProperty("viewCamera").objectReferenceValue = camera;
        so.FindProperty("sun").objectReferenceValue = sun;
        so.FindProperty("sides").objectReferenceValue = filter;
        // Leaf level 3 (1 m texels) instead of 2: finer terrain shadow edges on the dunes.
        so.FindProperty("leafLevel").intValue = 3;
        so.ApplyModifiedPropertiesWithoutUndo();
        return patchObject;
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

    /// <summary>Copies every staging value of the profile (capture fields excepted) into the DemoLook and sets its scene fields.</summary>
    public static void BakeLook(DemoLook look, TerrainStagingProfile profile, Camera cam, Light sun, Transform subject)
    {
        var from = new SerializedObject(profile);
        var to = new SerializedObject(look);
        SerializedProperty p = from.GetIterator();
        bool enter = true;
        while (p.NextVisible(enter))
        {
            enter = false;
            if (p.name == "m_Script" || p.name == "heroPose" || Array.IndexOf(CaptureFields, p.name) >= 0) continue;
            if (to.FindProperty(p.name) == null) throw new InvalidOperationException("DemoLook has no field " + p.name);
            to.CopyFromSerializedProperty(p);
        }
        StagingPose hero = profile.heroPose;
        Set(to, "heroYawDegrees").floatValue = hero.yawDegrees;
        Set(to, "heroPitchDegrees").floatValue = hero.pitchDegrees;
        Set(to, "heroDistanceInSubjectSizes").floatValue = hero.distanceInSubjectSizes;
        Set(to, "heroTargetHeightInSubjectSizes").floatValue = hero.targetHeightInSubjectSizes;
        Set(to, "viewCamera").objectReferenceValue = cam;
        Set(to, "sun").objectReferenceValue = sun;
        Set(to, "subject").objectReferenceValue = subject;
        Set(to, "subjectSize").floatValue = SubjectSize;
        Set(to, "frameCamera").boolValue = FrameCamera;
        Set(to, "rotateSubject").boolValue = RotateSubject;
        to.ApplyModifiedPropertiesWithoutUndo();
    }

    private static SerializedProperty Set(SerializedObject so, string name)
    {
        return so.FindProperty(name) ?? throw new InvalidOperationException("No property " + name + " on " + so.targetObject.GetType().Name);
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
