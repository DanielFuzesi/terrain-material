# Terrain Material demo

## Open and run

1. Open the repository folder in Unity 6000.3.8f1 (URP 17.3). Unity fetches Terrain Quadtree and Terrain Worldgen from their Git tags, so Git must be on the PATH.
2. Open `Assets/DemoStaged/MaterialPatchStaged.unity` and press Play.

An 8 km terrain patch floats on a plain background while the camera circles it. It is the floating patch of the Terrain Worldgen demo: Terrain Worldgen generates it live through its quadtree bridge from the demo settings in `Assets/DemoWorldgen` (copied from the terrain-worldgen demo at v0.1.1) with the fixed seed root 104729. In a 10 second loop the patch blends from its base look to the full material, holds, blends back and holds (2.5 s blend in, 3 s feature, 2.5 s blend out, 2 s base, eased with Smootherstep):

- Base: the flat staging colours all terrain demos share: pastel green that lightens with height, grey rock on steep slopes, shaded by the staging sun.
- Feature: the full terrain material: rock, grass and sand textures blended by layer weight and texture height, rock on steep ground, snow on the cold high ground, sediment in the gullies and terrain shadows, with parallax and triplanar detail close up.

The demo draws the staging colours over the material with falling opacity; the package shader is not changed for it. Timing, easing and the still blend are on `Staging Rig > Staging Showcase` (untick Animate to show Still Blend). Tick the `Staging Showcase Overlay` component on the same object to see the module name, the Base and Feature switch and the progress bar.

## What is where

- `Assets/DemoStaged`: the demo scene.
- `Assets/DemoWorldgen`: the Terrain Worldgen demo settings (`NoiseSettingsData.asset`) and the files Terrain Worldgen generates from them (`Generated/`).
- `Assets/Demo`: the patch scripts (`MaterialPatchDemo`, `BakedPatchSource`), compute shader, baked patch (`Data/MaterialPatchTerrain.bytes`), materials and CC0 textures. These are the package sample's files apart from its scene and README.
- `Assets/DemoTools`: the height source of the demo scene (`FixedSeedWorldgenSource`: the worldgen bridge with the fixed demo seeds), the capture link and the showcase target (`MaterialPatchShowcase` and its staging colour shader), this project only.
- `Assets/TerrainStaging`: the shared staging, showcase and capture tools, copied in and never edited here. See its `STAGING.md`.
- `Assets/Editor`: the scene builder (`MaterialDemoSceneBuilder.Build`, `UpdateSampleScene`) and the batch methods of `MaterialDemoBatch`: `CheckWorldgenMatch` (the live patch equals the Terrain Worldgen demo patch), `BakeSample` (writes the sample's baked patch), `CheckBake` (the sample's leaves equal the live ones), `CheckSampleBake` and `CheckShowcase`.

## Capture screenshots and videos

Everything is written to `Captures/` (ignored by Git). Run the commands from the project folder, with Unity closed on this project.

1. Build the capture player: menu Tools > Terrain Staging > Build Capture Player, or

   ```
   Unity.exe -batchmode -quit -buildTarget Win64 -projectPath . -executeMethod DanielFuzesi.Terrain.Staging.Editor.StagingCaptureBuild.BuildCapturePlayer -captureScene Assets/DemoStaged/MaterialPatchStaged.unity -capturePlayerOut Builds/Capture/TerrainMaterialCapture.exe -logFile Logs/capture-build.log
   ```

   A build rewrites a few settings files; restore them with `git checkout` before committing.

2. Square stills (1080 x 1080, rendered at 2160 and averaged down; add `-mediaSize 2160 -mediaSupersample 1` for 2160 x 2160):

   ```
   Builds/Capture/TerrainMaterialCapture.exe -mediaOut Captures/media-shots -mediaMode shots -mediaBlends 0,1 -screen-fullscreen 0 -screen-width 1080 -screen-height 1080
   ```

   Writes `shot-hero-blend000-1080.png` (staging colours) and `shot-hero-blend100-1080.png` (full material), plus `media.json` and `run.json`.

3. One loop as frames (300 frames at 30 fps, with the overlay):

   ```
   Builds/Capture/TerrainMaterialCapture.exe -mediaOut Captures/media-loop -mediaMode loop -mediaOverlay 1 -screen-fullscreen 0 -screen-width 1080 -screen-height 1080
   ```

   Writes `loop-hero-1080/frame_00000.png` to `frame_00299.png` and `wrap.png`, the frame after the last, which must equal frame 0.

4. Encode the frames to MP4 (menu Tools > Terrain Staging > Encode Loop Frames, or):

   ```
   Unity.exe -batchmode -projectPath . -executeMethod DanielFuzesi.Terrain.Staging.Editor.StagingMediaEncode.EncodeBatch -encodeFrames Captures/media-loop/loop-hero-1080 -encodeFps 30
   ```

   Writes `Captures/media-loop/loop-hero-1080.mp4`, a seamless loop. Encoding needs ffmpeg on the PATH (or `-encodeFfmpeg <path to ffmpeg.exe>`), and the loop must be a whole number of seconds.

5. Check the loop and the video (needs ffmpeg and ffprobe on the PATH):

   ```
   python "Assets/TerrainStaging/Tools~/check_loop.py" loop Captures/media-loop --mp4 Captures/media-loop/loop-hero-1080.mp4
   ```

   The last line must be `RESULT PASS`.

With an editor open, Tools > Terrain Staging > Record One Loop (Recorder) records the same loop with Unity Recorder to `Captures/recorder/loop-hero-1080.mp4` (the "With Overlay" item adds the overlay). It also needs ffmpeg on the PATH.

README screenshot: `docs/terrain-material.png`, a 1080 x 1080 PNG made with `-mediaMode shots -mediaBlends 1 -mediaOverlay 0` at the hero pose, shrunk losslessly to under 1 MB. Videos are not committed.

All options, outputs and exit codes: `Assets/TerrainStaging/STAGING.md`, section "Media capture".

## Use Terrain Material in another project

1. A Unity 6000.3 project with URP 17.3, the Forward+ rendering path in the URP renderer and linear colour space.
2. Install Terrain Quadtree first, then Terrain Material, by Git URL (Package Manager > + > Install package from git URL; Unity does not resolve Git dependencies between packages):

   ```
   https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.2.0
   https://github.com/DanielFuzesi/terrain-material.git?path=/Packages/com.danielfuzesi.terrain.material#v0.1.1
   ```

3. A height source that writes heights, normals, temperature, the surface mask and three layer weights (0 rock, 1 default ground, 2 sand): for example Terrain Worldgen through its quadtree bridge (`QuadtreeWorldgenSource`, see its README), or your own `TerrainHeightSource`.
4. A material with the `Custom/ProceduralTerrain` shader, with albedo, normal and height textures for the Mountain, Plains and Desert layers, set as the `Instanced Material` of the `LinearQuadTreeManager`. Optionally a `Custom/HazeSky` skybox, kept in step by the material's Atmosphere section.

The package's Material Patch sample draws a baked copy of the demo patch without a manager or a world generator.
