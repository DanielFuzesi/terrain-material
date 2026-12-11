# Changelog

## 0.1.1 (2026-12-11)

- Material Patch sample: the gully mask follows the massif valleys only, the massif crests are rounded and the sand
  border is a wavy line, which removes the folded rock, the light seams and the straight sand to grass edge.
- Material Patch sample: parallax and triplanar mapping are on in the sample material, and the patch has more relief
  under the staging light (dunes across the sun, a winding escarpment, taller hills).
- Material Patch sample: MaterialPatchDemo can draw an optional overlay material, and a README explains the sample.
- Repository demo project: one demo scene on the shared staging that loops from flat staging colours to the full
  material, a square capture tool for screenshots and one-loop videos, and a square README image. It uses Terrain
  Quadtree 0.2.0.
- No change to the package code.

## 0.1.0 (2026-12-11)

First release.

- Tessellated URP terrain shader for Terrain Quadtree leaves: three layers blended by weight and height, slope rock, snow, gully sediment, parallax and triplanar mapping, terrain shadows and distance haze.
- Haze skybox shader and a custom material inspector.
- Verification batch method, Edit Mode tests and the Material Patch sample with CC0 textures.
