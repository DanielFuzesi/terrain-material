using System;
using System.Collections;
using System.Collections.Generic;
using DanielFuzesi.Terrain.Material.Samples;
using DanielFuzesi.Terrain.Staging;
using UnityEngine;

/// <summary>
/// Connects the Material Patch demo to the staging capture. The capture waits until the patch is built, and the
/// orbit camera stands still while a capture runs. Options for proof captures (command line of the capture player):
///   -demoCapturePose closeup     the camera looks at the escarpment from close by instead of the staging pose
///   -demoCaptureParallax 0       parallax off on the patch material
///   -demoCaptureSlopeRock 0      slope rock off (both slope angles 90 degrees)
/// Writes no files of its own; capture.json lists the options in force.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class MaterialPatchCaptureSource : MonoBehaviour, IStagingCaptureSource
{
    [SerializeField] private MaterialPatchDemo patch;
    [SerializeField] private PatchOrbitCamera orbit;
    [SerializeField] private Camera viewCamera;

    private bool closeup;
    private bool parallax = true;
    private bool slopeRock = true;
    private bool applied;

    public string CaptureName => "materialPatch";
    public bool IsReady => patch != null && patch.IsReady && applied;
    public string CaptureError => patch == null ? "no MaterialPatchDemo assigned" : null;

    private void Awake()
    {
        closeup = Argument("-demoCapturePose") == "closeup";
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

    private void LateUpdate()
    {
        if (!closeup || !StagingRig.CaptureActive || viewCamera == null) return;
        // Close look at the escarpment face, so parallax and slope rock fill the frame.
        var target = new Vector3(25f, MaterialPatchShape.Height(new Vector2(25f, 0f)) - 4f, 0f);
        Vector3 position = target + new Vector3(-30f, 9f, -22f);
        position.y = Mathf.Max(position.y, MaterialPatchShape.Height(new Vector2(position.x, position.z)) + 4f);
        viewCamera.transform.SetPositionAndRotation(position, Quaternion.LookRotation(target - position, Vector3.up));
    }

    public IEnumerator WritePoseFiles(string folder, string poseName, List<string> written)
    {
        yield break;
    }

    public string DescribeJson()
    {
        return "{ \"name\": \"materialPatch\", \"closeup\": " + Bool(closeup) + ", \"parallax\": " + Bool(parallax)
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
