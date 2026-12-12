using System;
using System.Collections;
using System.Collections.Generic;
using DanielFuzesi.Terrain.Material.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEngine;

/// <summary>
/// Connects the Material Patch demo to the staging capture. The capture waits until the patch is built, and the
/// orbit camera stands still while a capture runs. Options for diagnosis captures (command line of the capture player):
///   -demoCaptureParallax 0       parallax off on the patch material (a player build may strip the variant without
///                                parallax, so this is a diagnosis aid only)
///   -demoCaptureSlopeRock 0      slope rock off (both slope angles 90 degrees)
/// Writes no files of its own; capture.json lists the options in force and the patch it shows (seed root, size and
/// grid points per side).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class MaterialPatchCaptureSource : MonoBehaviour, IStagingCaptureSource
{
    [SerializeField] private MaterialPatchDemo patch;
    [SerializeField] private PatchOrbitCamera orbit;
    [SerializeField] private Camera viewCamera;
    [SerializeField] private FixedSeedWorldgenSource seeds;

    private bool parallax = true;
    private bool slopeRock = true;
    private bool applied;

    public string CaptureName => "materialPatch";
    public bool IsReady => patch != null && patch.IsReady && applied;
    public string CaptureError => patch == null ? "no MaterialPatchDemo assigned" : null;

    private void Awake()
    {
        parallax = Argument("-demoCaptureParallax") != "0";
        slopeRock = Argument("-demoCaptureSlopeRock") != "0";
    }

    private void Update()
    {
        if (StagingRig.CaptureActive && orbit != null && orbit.enabled) orbit.enabled = false;
        if (applied || patch == null || !patch.IsReady) return;
        if (!parallax) patch.MaterialInstance.DisableKeyword("_USE_PARALLAX_MAPPING_ON");
        if (!slopeRock)
        {
            patch.MaterialInstance.SetFloat("_SlopeRockStart", 90f);
            patch.MaterialInstance.SetFloat("_SlopeRockEnd", 90f);
        }
        applied = true;
    }

    public IEnumerator WritePoseFiles(string folder, string poseName, List<string> written)
    {
        yield break;
    }

    public string DescribeJson()
    {
        int seedRoot = seeds != null ? seeds.SeedRoot : 0;
        int patchSize = patch != null ? patch.PatchSize : 0;
        int resolution = patch != null ? (1 << patch.LeafLevel) * 64 + 1 : 0;
        return "{ \"name\": \"materialPatch\", \"seedRoot\": " + seedRoot + ", \"patchSize\": " + patchSize
               + ", \"resolution\": " + resolution + ", \"parallax\": " + Bool(parallax)
               + ", \"slopeRock\": " + Bool(slopeRock) + " }";
    }

    private static string Bool(bool value) => value ? "true" : "false";

    private static string Argument(string name)
    {
        string[] args = Environment.GetCommandLineArgs();
        for (int i = 0; i < args.Length - 1; i++)
            if (args[i] == name) return args[i + 1];
        return null;
    }
}
