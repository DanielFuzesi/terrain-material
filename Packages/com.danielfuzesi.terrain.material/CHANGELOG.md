# Changelog

## 0.2.0 (2026-12-12)

- Getting Started window (Window > Terrain > Material > Getting Started): what the package does, the Git URLs to add
  in order, the steps to set up a scene, and buttons that open the demo scene (importing the Material Patch sample
  when needed), copy the URLs and open the README. It opens once per project after install, never in batch mode, and
  remembers that in the project's UserSettings folder.
- Terrain Quadtree 0.2.0 or later is required (was 0.1.0).
- The package now lists the built-in UI Toolkit module (com.unity.modules.uielements) it uses.
- Material Patch sample: the patch is a baked copy of the 8 km Terrain Worldgen demo patch (seed root 104729), read by
  the new BakedPatchSource from Data/MaterialPatchTerrain.bytes; the sample still needs only Terrain Quadtree.
- Material Patch sample: MaterialPatchDemo takes any TerrainHeightSource, builds its side walls from the generated
  heights and can draw an optional overlay material; the procedural demo terrain is removed.
- Material Patch sample: parallax and triplanar mapping are on, the sample material is set up for the 8 km patch, and
  a short README explains the sample.
- Repository demo project: generates the same patch live with Terrain Worldgen through its quadtree bridge on the
  shared staging, loops from flat staging colours to the full material, and has a square capture tool for screenshots
  and one-loop videos and a square README image. It uses Terrain Quadtree 0.3.0 and Terrain Worldgen 0.2.0.
- Material inspector: the Terrain Shadow tooltip names Shadow Reach on the height source (Terrain Worldgen's Quadtree
  Worldgen Source) instead of the terrain manager.
- Material Patch sample: the material's Parallax and Triplanar toggles are on, as its shader keywords always were,
  so the inspector shows what renders.
- The window and that tooltip are the only package code changes since 0.1.0.

## 0.1.0 (2026-12-11)

First release.

- Tessellated URP terrain shader for Terrain Quadtree leaves: three layers blended by weight and height, slope rock, snow, gully sediment, parallax and triplanar mapping, terrain shadows and distance haze.
- Haze skybox shader and a custom material inspector.
- Verification batch method, Edit Mode tests and the Material Patch sample with CC0 textures.
