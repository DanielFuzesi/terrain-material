# Terrain Material demo project

Terrain Material is a tessellated URP material for Terrain Quadtree leaves: it blends three texture layers by weight and height, turns steep ground to rock, and adds parallax, triplanar cliffs, snow, gully sediment and terrain shadows. A haze skybox shader shares its distance fog, and a custom inspector groups its settings.

## Run the demo

1. Open this folder in Unity 6000.3.8f1 (URP 17.3 is set up). Unity fetches Terrain Quadtree and Terrain Worldgen from GitHub, so Git must be on the PATH.
2. Open `Assets/DemoStaged/MaterialPatchStaged.unity` and press Play.

The camera circles the 8 km floating patch of the Terrain Worldgen demo, generated live with the same settings and seed. Every 10 seconds it fades from the flat staging colours (Base) to the full material with rock, grass, sand, snow, gully sediment and terrain shadows (Feature) and back.

## Add Terrain Material to a project

Requirements: Unity 6000.3, URP 17.3 with the Forward+ rendering path, linear colour space.

1. In the Package Manager choose + > Install package from git URL and add, in this order (Unity does not resolve Git dependencies between packages):

       https://github.com/DanielFuzesi/terrain-quadtree.git?path=/Packages/com.danielfuzesi.terrain.quadtree#v0.3.0
       https://github.com/DanielFuzesi/terrain-material.git?path=/Packages/com.danielfuzesi.terrain.material#v0.2.0

2. In every URP renderer asset your quality levels use, set Rendering Path to Forward+ (a new URP project has two: PC_Renderer and Mobile_Renderer).
3. Set up Terrain Quadtree (Window > Terrain > Quadtree > Getting Started) with a height source that writes height, normal, temperature, the surface mask and three layer weights (0 Mountain: rock, 1 Plains: default ground, 2 Desert: sand): Terrain Worldgen's Quadtree Worldgen Source, set up by the With Terrain Quadtree steps of Window > Terrain > Worldgen > Getting Started (the manager's Height Source, Generate, Heights Compute, Seed Manager), or your own `TerrainHeightSource`.
4. Duplicate the Material Patch sample's `Materials/MaterialPatchTerrain.mat` (Package Manager > Terrain Material > Samples; CC0 textures Rock030, Grass004 and Ground080 for the Mountain, Plains and Desert biomes, tiling and tints set), or create a material with the `Custom/ProceduralTerrain` shader and give those biomes (Biomes tab) albedo, normal and height textures. Set it as the Instanced Material of the Linear Quad Tree Manager. For the full Terrain Worldgen world set Snow Temperature (Settings tab, Snow) to -0.6; the sample's -0.84 suits its smaller patch.
5. Under Window > Rendering > Lighting > Environment, set Sun Source to your directional light: the terrain shadows follow it and are off without it. Optional: a new material with the `Custom/HazeSky` shader, its values left as they are, set as the Skybox Material there, with Fog turned on (the demo world uses Exponential Squared, density 0.0002, colour (0.66, 0.74, 0.8)) and the camera's Background Type set to Skybox. The terrain's distance haze and the HazeSky sky take their colour from the fog; the Atmosphere section on the material's Settings tab edits both, so the sky material needs no values of its own.

Terrain Worldgen (optional) writes the layer weights the material blends, through its Quadtree Worldgen Source:

    https://github.com/DanielFuzesi/terrain-worldgen.git?path=/Packages/com.danielfuzesi.terrain.worldgen#v0.2.0

The Material Patch sample draws a baked copy of the Terrain Worldgen demo patch with a ready material (`Materials/MaterialPatchTerrain.mat`) and needs only Terrain Quadtree.

Window > Terrain > Material > Getting Started shows these steps, copies the URLs and opens the demo scene.

Screenshots and videos: `Assets/TerrainStaging/STAGING.md`, section "Media capture".
