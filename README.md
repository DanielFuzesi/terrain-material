# Terrain Material

A tessellated URP material for terrain drawn by Terrain Quadtree. It blends three texture layers by weight and height, turns steep ground to rock, and adds parallax, triplanar mapping on cliffs, snow, sediment in gullies, terrain shadows and a distance haze that a matching skybox shares.

What it does:

- Blends three layers from per-texel weights that a world generator writes (for example Terrain Worldgen), using each layer's height map to shape the transitions.
- Works out slope rock, snow and gully sediment in the shader from the leaf data.
- Parallax mapping that fades with distance, and triplanar mapping where the ground is steep.
- A haze skybox shader and a custom material inspector.

![A floating terrain patch with rock, grass and sand textures and snow on the high ground, seen from a three-quarter view](docs/terrain-material.png)

The screenshot shows this repository's demo scene with the full material, drawn with three CC0 texture sets from ambientCG. The demo generates the 8 km floating patch of the Terrain Worldgen demo (same seed and settings) through worldgen's quadtree bridge, so the demo project also installs Terrain Worldgen. In the demo the patch blends from flat staging colours to the full material and back. `Assets/README.md` explains how to run it and use the material in another project; the capture tool for screenshots and videos is described in `Assets/TerrainStaging/STAGING.md`. The package's Material Patch sample draws a baked copy of the same patch and needs only Terrain Quadtree.

## Install

Terrain Material needs Terrain Quadtree. Unity does not resolve Git dependencies between packages, so add both in the Package Manager (+ > Install package from git URL), quadtree first:

    https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.3.0
    https://github.com/DanielFuzesi/terrain-material.git?path=/Packages/com.danielfuzesi.terrain.material#v0.2.0

After install, Window > Terrain > Material > Getting Started shows the setup steps.

## Requirements

- Unity 6000.3 and URP 17.3 (tested with Unity 6000.3.8f1).
- The Forward+ rendering path in your URP renderer: the shader always uses the Forward+ light loop.
- Terrain Quadtree 0.2.0 or later (the demo project uses 0.3.0).

## Credits

- Normal maps are blended with Reoriented Normal Mapping from "Blending in Detail" by Colin Barré-Brisebois and Stephen Hill (2012).
- The triplanar blend weights follow the Triplanar Mapping tutorial by Jasper Flick (Catlike Coding): https://catlikecoding.com/unity/tutorials/advanced-rendering/triplanar-mapping/
- The triplanar normal mapping follows "Normal Mapping for a Triplanar Shader" by Ben Golus.
- The sample uses Rock030, Grass004 and Ground080 from ambientCG (https://ambientcg.com), CC0 1.0.
- The tiling hash is "Hash without Sine" by David Hoskins (MIT).

## Licence

MIT, see [LICENSE](LICENSE). Third-party notices: see [THIRD_PARTY_NOTICES.md](THIRD_PARTY_NOTICES.md).
