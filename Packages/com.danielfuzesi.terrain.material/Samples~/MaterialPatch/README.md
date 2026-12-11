# Material Patch sample

A 512 m terrain patch floating on a plain background, drawn with the Terrain Material shader and three CC0 texture sets from ambientCG (rock, grass and sand). Steep ground turns to rock, parallax adds depth close up, the massif has a snow cap, and the camera orbits the patch. The sample needs Terrain Quadtree but no world generator.

## Open and run

1. Use a project with URP 17.3, the Forward+ rendering path and linear colour space, with Terrain Quadtree and Terrain Material installed.
2. Package Manager > Terrain Material > Samples > Material Patch > Import.
3. Open `MaterialPatch.unity` and press Play.

The scene sets its own camera, sun and background with `Demo Look`. `MaterialPatchDemo` fills the patch's leaves once with `Shaders/MaterialPatch.compute` and draws them with `Materials/MaterialPatchTerrain.mat`; that material's inspector shows the material's settings.

## Animation and capture tool

The sample shows the full material only. The animation from flat staging colours to the full material and the square screenshot and video capture tool live in the repository's demo project, https://github.com/DanielFuzesi/terrain-material, under `Assets/TerrainStaging`, with the scene `Assets/DemoStaged/MaterialPatchStaged.unity`. Its `Assets/README.md` explains both.

## Use the material in your own terrain

1. A Unity 6000.3 project with URP 17.3, Forward+ and linear colour space.
2. Install Terrain Quadtree, then Terrain Material, by Git URL (Package Manager > + > Install package from git URL):
   `https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.1.0` and
   `https://github.com/DanielFuzesi/terrain-material.git?path=/Packages/com.danielfuzesi.terrain.material#v0.1.0`.
3. A height source that writes heights, normals, temperature, the surface mask and three layer weights (0 rock, 1 default ground, 2 sand), for example Terrain Worldgen through `QuadtreeWorldgenSource`, or your own `TerrainHeightSource`.
4. A `Custom/ProceduralTerrain` material with textures for the Mountain, Plains and Desert layers as the `Instanced Material` of the `LinearQuadTreeManager`; optionally a `Custom/HazeSky` skybox.
