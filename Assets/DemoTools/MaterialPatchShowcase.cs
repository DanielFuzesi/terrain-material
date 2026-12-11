using DanielFuzesi.Terrain.Material.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEngine;

/// <summary>
/// Showcase target of the Material Patch demo. Blend 0 draws the patch in the flat staging colours (the shared colour
/// ramp and shading, from the same leaf heights and normals), blend 1 with the full terrain material. In between the
/// staging colours are drawn over the material with opacity 1 - blend, a crossfade in linear light. Each end draws one
/// pass only. Writes no assets; allocates nothing after the staging material is created.
/// </summary>
[DisallowMultipleComponent]
public sealed class MaterialPatchShowcase : MonoBehaviour, IStagingShowcaseTarget
{
    private static readonly int OpacityId = Shader.PropertyToID("_StagingOpacity");

    [SerializeField] private MaterialPatchDemo patch;
    [Tooltip("Shader of the staging colour pass (DanielFuzesi/Terrain Material/Patch Staging Colours).")]
    [SerializeField] private Shader stagingShader;

    private Material staging;
    private float blend = 1f;

    public string ShowcaseTitle => "Terrain Material";

    /// <summary>The blend last set: 0 staging colours, 1 full material.</summary>
    public float Blend => blend;

    public void SetFeatureBlend(float value)
    {
        blend = Mathf.Clamp01(value);
        Apply();
    }

    private void OnEnable() => Apply();

    // The patch fills its leaves in Start; bind the staging pass once they exist.
    private void Update()
    {
        if (staging != null || patch == null || !patch.IsReady || stagingShader == null) return;
        staging = new Material(stagingShader) { name = "Patch Staging Colours (Showcase)", hideFlags = HideFlags.DontSave };
        patch.BindLeaves(staging);
        Apply();
    }

    private void Apply()
    {
        if (patch == null) return;
        if (staging == null)
        {
            patch.Overlay = null;
            patch.DrawTerrain = true;
            return;
        }
        staging.SetFloat(OpacityId, 1f - blend);
        patch.Overlay = blend < 1f ? staging : null;
        patch.DrawTerrain = blend > 0f;
    }

    private void OnDisable()
    {
        if (patch == null) return;
        patch.Overlay = null;
        patch.DrawTerrain = true;
    }

    private void OnDestroy()
    {
        if (staging == null) return;
        if (Application.isPlaying) Destroy(staging);
        else DestroyImmediate(staging);
        staging = null;
    }
}
