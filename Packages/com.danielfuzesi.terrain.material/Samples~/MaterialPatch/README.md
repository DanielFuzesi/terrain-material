# Material Patch sample

The 8 km floating patch of the Terrain Worldgen demo (seed root 104729), baked into `Data/MaterialPatchTerrain.bytes` and drawn with the Terrain Material shader and three CC0 texture sets from ambientCG (rock, grass and sand), while the camera orbits it. It needs only Terrain Quadtree, no world generator.

## Run

1. Use a project with URP 17.3 as the active render pipeline, the Forward+ rendering path and linear colour space.
2. Open `MaterialPatch.unity` in this folder and press Play. Window > Terrain > Material > Getting Started > Open demo scene imports this sample and opens it.

`MaterialPatchDemo` fills the patch once from its height source, here `BakedPatchSource`, and draws it with `Materials/MaterialPatchTerrain.mat`. It takes any `TerrainHeightSource`, so a live generator can take its place. The terrain shadows are baked for the scene's sun.

## Use the material in your own terrain

1. In every URP renderer asset your quality levels use, set Rendering Path to Forward+ (a new URP project has two: PC_Renderer and Mobile_Renderer).
2. Set up Terrain Quadtree (Window > Terrain > Quadtree > Getting Started) with a height source that writes height, normal, temperature, the surface mask and three layer weights (0 rock, 1 default ground, 2 sand): Terrain Worldgen's Quadtree Worldgen Source, set up by the With Terrain Quadtree steps of Window > Terrain > Worldgen > Getting Started (the manager's Height Source, Generate, Heights Compute, Seed Manager), or your own `TerrainHeightSource`.
3. Create a material with the `Custom/ProceduralTerrain` shader, give its Mountain, Plains and Desert biomes (Biomes tab) albedo, normal and height textures, and set it as the Instanced Material of the Linear Quad Tree Manager. Snow Temperature (Settings tab, Snow) sets the snow line: -0.6 puts snow on the summits of the full Terrain Worldgen world; the Material Patch sample uses -0.84 for its smaller patch. This sample's material is a starting point.
4. Under Window > Rendering > Lighting > Environment, set Sun Source to your directional light: the terrain shadows follow it and are off without it. Optional: a skybox material with the `Custom/HazeSky` shader, set as the Skybox Material there, with Fog turned on (the demo world uses Exponential Squared, density 0.0002, colour (0.66, 0.74, 0.8)). The terrain's distance haze and the HazeSky sky take their colour from the fog. The Atmosphere section on the material's Settings tab edits this ambient light, fog and skybox next to the terrain.
