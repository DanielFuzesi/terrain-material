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
/// (Assets/Demo/MaterialPatch.unity, plain camera and light with the staging values baked in) and the staged scene
/// (Assets/DemoTools/MaterialPatchStaged.unity, the shared staging rig, used for captures).
/// Batch: -batchmode -executeMethod MaterialDemoSceneBuilder.Build
/// </summary>
public static class MaterialDemoSceneBuilder
{
    private const string ShaderPath = "Packages/com.danielfuzesi.terrain.material/Shaders/Terrain/ProceduralTerrain.shader";
    private const string LitPath = "Packages/com.unity.render-pipelines.universal/Shaders/Lit.shader";
    private const string TexturesPath = "Assets/Demo/Textures";
    private const string TerrainMaterialPath = "Assets/Demo/Materials/MaterialPatchTerrain.mat";
    private const string SidesMaterialPath = "Assets/Demo/Materials/PatchSides.mat";
    private const string ComputePath = "Assets/Demo/Shaders/MaterialPatch.compute";
    private const string SampleScenePath = "Assets/Demo/MaterialPatch.unity";
    private const string StagedScenePath = "Assets/DemoTools/MaterialPatchStaged.unity";
    private const string ProfilePath = "Assets/TerrainStaging/TerrainStaging.asset";
    private const string RigPath = "Assets/TerrainStaging/StagingRig.prefab";
    private const float PatchSize = 512f;

    private static readonly string[] Sets = { "Rock030", "Grass004", "Ground080" };
    private static readonly string[] Layers = { "Mountain", "Plains", "Desert" };
    private static readonly float[] Tiling = { 50f, 70f, 60f };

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
            terrain.SetColor($"_{layer}Tint", Color.white);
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
        terrain.SetFloat("_DebugMode", 0f);
        terrain.SetFloat("_USE_PARALLAX_MAPPING", 1f);
        terrain.SetFloat("_USE_TRIPLANAR_MAPPING", 1f);
        terrain.shaderKeywords = new[] { "_DEBUGMODE_OFF", "_USE_PARALLAX_MAPPING_ON", "_USE_TRIPLANAR_MAPPING_ON" };
        terrain = SaveMaterial(terrain, TerrainMaterialPath);

        // 3. Side material, the staging side colour.
        var lit = AssetDatabase.LoadAssetAtPath<Shader>(LitPath);
        if (lit == null) throw new InvalidOperationException("shader not found: " + LitPath);
        var sidesMaterial = new Material(lit) { name = "PatchSides" };
        sidesMaterial.SetColor("_BaseColor", profile.sideColour);
        sidesMaterial.SetFloat("_Smoothness", 0.1f);
        sidesMaterial = SaveMaterial(sidesMaterial, SidesMaterialPath);

        var compute = Load<ComputeShader>(ComputePath);
        AssetDatabase.SaveAssets();

        BuildSampleScene(profile, terrain, sidesMaterial, compute);
        BuildStagedScene(profile, terrain, sidesMaterial, compute);

        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(StagedScenePath, true) };
        AssetDatabase.SaveAssets();
        Debug.Log("[MaterialDemoBuilder] built " + SampleScenePath + " and " + StagedScenePath);
    }

    // The sample carries no staging code: a plain camera, light and render settings with the staging values.
    private static void BuildSampleScene(TerrainStagingProfile profile, Material terrain, Material sidesMaterial, ComputeShader compute)
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var cameraObject = new GameObject("Main Camera") { tag = "MainCamera" };
        var camera = cameraObject.AddComponent<Camera>();
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = profile.backgroundColour;
        camera.fieldOfView = profile.fieldOfView;
        camera.nearClipPlane = profile.nearClipInSubjectSizes * PatchSize;
        camera.farClipPlane = profile.farClipInSubjectSizes * PatchSize;
        var data = cameraObject.AddComponent<UniversalAdditionalCameraData>();
        data.renderPostProcessing = true;
        data.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        data.antialiasingQuality = AntialiasingQuality.High;
        var orbit = cameraObject.AddComponent<PatchOrbitCamera>();
        ConfigureOrbit(orbit, profile);
        PlaceHero(cameraObject.transform, profile);

        var sunObject = new GameObject("Sun");
        var sun = sunObject.AddComponent<Light>();
        sun.type = LightType.Directional;
        sunObject.transform.rotation = Quaternion.Euler(profile.sunEuler);
        sun.color = profile.sunColour;
        sun.intensity = profile.sunIntensity;
        sun.shadows = LightShadows.None;

        ApplyRenderSettings(profile, sun);
        CreatePatch(terrain, sidesMaterial, compute, camera, sun);

        if (!EditorSceneManager.SaveScene(scene, SampleScenePath)) throw new InvalidOperationException("could not save " + SampleScenePath);
    }

    // The repository's capture scene: the shared staging rig frames and lights the patch.
    private static void BuildStagedScene(TerrainStagingProfile profile, Material terrain, Material sidesMaterial, ComputeShader compute)
    {
        EnsureFolder("Assets", "DemoTools");
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rigObject = (GameObject)PrefabUtility.InstantiatePrefab(Load<GameObject>(RigPath), scene);
        var rig = rigObject.GetComponent<StagingRig>();
        Camera camera = rig.GetComponentInChildren<Camera>();
        Light sun = rig.GetComponentInChildren<Light>();

        GameObject patchObject = CreatePatch(terrain, sidesMaterial, compute, camera, sun);
        // The patch is drawn in world space, so the rig cannot turn it: the camera circles instead.
        rig.Configure(profile, camera, sun, patchObject.transform, PatchSize, true, false);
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

    private static GameObject CreatePatch(Material terrain, Material sidesMaterial, ComputeShader compute, Camera camera, Light sun)
    {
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

    private static void PlaceHero(Transform camera, TerrainStagingProfile profile)
    {
        Vector3 position = StagingRig.PosePosition(Vector3.zero, PatchSize, profile.heroPose, out Vector3 target);
        camera.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, Vector3.up));
    }

    private static void ApplyRenderSettings(TerrainStagingProfile profile, Light sun)
    {
        RenderSettings.skybox = null;
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = profile.ambientColour;
        RenderSettings.fog = false;
        RenderSettings.fogColor = profile.backgroundColour;
        RenderSettings.sun = sun;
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
