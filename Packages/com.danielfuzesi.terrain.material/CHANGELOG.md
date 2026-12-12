# Changelog

## Unreleased

- Material Patch sample: the patch is a baked copy of the 8 km Terrain Worldgen demo patch (seed root 104729), read by
  the new BakedPatchSource from Data/MaterialPatchTerrain.bytes; the sample still needs only Terrain Quadtree.
- Material Patch sample: MaterialPatchDemo takes any TerrainHeightSource, builds its side walls from the generated
  heights and can draw an optional overlay material; the procedural demo terrain is removed.
- Material Patch sample: parallax and triplanar mapping are on, the sample material is set up for the 8 km patch, and
  a README explains the sample.
- Repository demo project: generates the same patch live with Terrain Worldgen 0.1.1 and Terrain Quadtree 0.2.0 on the
  shared staging, loops from flat staging colours to the full material, and has a square capture tool for screenshots
  and one-loop videos and a square README image.
- No change to the package code.

## 0.1.0 (2026-12-11)

First release.

- Tessellated URP terrain shader for Terrain Quadtree leaves: three layers blended by weight and height, slope rock, snow, gully sediment, parallax and triplanar mapping, terrain shadows and distance haze.
- Haze skybox shader and a custom material inspector.
- Verification batch method, Edit Mode tests and the Material Patch sample with CC0 textures.
