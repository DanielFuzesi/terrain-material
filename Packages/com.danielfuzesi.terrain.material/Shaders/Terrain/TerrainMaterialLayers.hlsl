#ifndef TERRAIN_MATERIAL_LAYERS_INCLUDED
#define TERRAIN_MATERIAL_LAYERS_INCLUDED

// Layer order of the material's weight input (biome_weights): the data source writes its weights in
// this order. Mirrored by TerrainMaterialLayers.cs: change both or neither.
#define TERRAIN_MATERIAL_LAYER_COUNT 3    // the _Mountain*, _Plains* and _Desert* layers, in that order
#define TERRAIN_MATERIAL_ROCK_LAYER 0     // shown on steep ground whatever the weights (_Mountain*)
#define TERRAIN_MATERIAL_DEFAULT_LAYER 1  // used where a texel carries no weight (_Plains*)

#endif
