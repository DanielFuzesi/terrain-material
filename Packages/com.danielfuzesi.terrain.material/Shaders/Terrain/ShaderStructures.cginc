#ifndef SHADER_STRUCTURES_INCLUDED
#define SHADER_STRUCTURES_INCLUDED

// Domain shader output of the terrain material. The leaf stage structs (appdata, VS_OUTPUT, HS_OUTPUT,
// TessellationFactors) come from the quadtree package's TerrainLeafStructures.hlsl.
struct DS_OUTPUT {
    float4 pos : SV_POSITION;
    float2 terrainUV : TEXCOORD0;
    nointerpolation uint key_id : TEXCOORD2;  // Id of the quadtree node
    float2 detailUV : TEXCOORD3;
    float3 worldPos : TEXCOORD4; // World position for tangent calculation
    float3 viewDirectionWS : TEXCOORD5;
    float fogFactor : TEXCOORD6;
    float4 haze : TEXCOORD7; // rgb = haze colour in this view direction, a = fade to it before the view distance
};

#endif
