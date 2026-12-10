// Biome layer sampling for the terrain material: weights, height blending, tiling variation, slope
// rock and snow.
//
// hash22 is "Hash without Sine" by David Hoskins (https://www.shadertoy.com/view/4djSRW), ported to
// HLSL, used under the MIT License:
//
// Copyright (c) 2014 David Hoskins
//
// Permission is hereby granted, free of charge, to any person obtaining a copy
// of this software and associated documentation files (the "Software"), to deal
// in the Software without restriction, including without limitation the rights
// to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
// copies of the Software, and to permit persons to whom the Software is
// furnished to do so, subject to the following conditions:
//
// The above copyright notice and this permission notice shall be included in all
// copies or substantial portions of the Software.
//
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
// IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
// FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
// AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
// LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
// OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
// SOFTWARE.

#ifndef TEXTURE_SAMPLING_INCLUDED
#define TEXTURE_SAMPLING_INCLUDED

// Leaf layout (plane_size, rowLength, grid and texel helpers) and the material's layer order.
#include "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/TerrainLeafLayout.hlsl"
#include "TerrainMaterialLayers.hlsl"

// Albedo textures
Texture2D _MountainTex;
Texture2D _PlainsTex;
Texture2D _DesertTex;

// Normal maps
Texture2D _MountainNormal;
Texture2D _PlainsNormal;
Texture2D _DesertNormal;

// Parallax displacement height maps
Texture2D _MountainHeight;
Texture2D _PlainsHeight;
Texture2D _DesertHeight;

// xy = 1 / size, zw = size in texels. Used to pick height map mips explicitly.
float4 _MountainHeight_TexelSize;
float4 _PlainsHeight_TexelSize;
float4 _DesertHeight_TexelSize;

// Only need a single sampler as all biome textures use the same sampling mode.
SamplerState sampler_MountainTex;

float4 _MountainTex_ST;
float4 _PlainsTex_ST;
float4 _DesertTex_ST;

float4 _MountainTint;
float4 _PlainsTint;
float4 _DesertTint;

float _MountainHeightScale;
float _PlainsHeightScale;
float _DesertHeightScale;

float _MountainBumpScale;
float _PlainsBumpScale;
float _DesertBumpScale;

float _MountainSmoothness;
float _PlainsSmoothness;
float _DesertSmoothness;

float _MountainMetallic;
float _PlainsMetallic;
float _DesertMetallic;

// Degrees added to the rock slope angles in each biome: sand stands at up to ~34 degrees, so a
// desert can keep its dune slip faces sandy while its cliffs still turn to rock.
float _MountainRockSlope;
float _PlainsRockSlope;
float _DesertRockSlope;

// Detail texture coordinates are derived from world XZ using this world-space period.
float _TextureWorldSize;
float _TriplanarBlendOffset;
float _TriplanarBlendExponent;
float _SlopeRockStart;
float _SlopeRockEnd;
float _SnowTemperature;
float _SnowBlend;
float _SnowMaxSlope;
float4 _SnowColor;
// Degrees from +Z towards +X the sun shines from over a day; slopes facing it lose their snow first.
float _SnowSunAzimuth;
float _SnowSunExposure;
float _SnowGullyFill;

// Erosion ridge (+1) / gully (-1) mask: gullies keep their soil on steeper ground and collect sediment.
float _GullySoilBias;
float4 _SedimentColor;
float _SedimentStrength;

// Lighting. Terrain shadows compare the baked horizon tangent with the sun's elevation; softness is
// the half-width of the penumbra in tangent units. Shade colour fills whatever the sun does not reach.
float _TerrainShadowStrength;
float _TerrainShadowSoftness;
float _LightWrap;
float4 _ShadeColor;
float _GullyOcclusion;

// Terrain is fully haze at terrain_covered_distance (or at the camera's far plane, if that is
// nearer): the distance the quadtree always covers around the camera, set by LinearQuadTreeManager.
// The fade starts at this fraction of it.
float terrain_covered_distance;
float _HorizonFadeStart;

// Height-based material blending between biomes.
float _BlendDepth;
float _BlendHeightStrength;

// Texture repetition breakup.
// Per material: noise frequency in detail UV units, tile offset size, the width of the
// cross-fade between two variations and the random rotation range (1 = any orientation).
float _MountainVariationScale;
float _PlainsVariationScale;
float _DesertVariationScale;
float _MountainVariationOffset;
float _PlainsVariationOffset;
float _DesertVariationOffset;
float _MountainVariationBlend;
float _PlainsVariationBlend;
float _DesertVariationBlend;
float _MountainVariationRotation;
float _PlainsVariationRotation;
float _DesertVariationRotation;
float _TilingVariationCells;
float _MacroVariationStrength;

// Biomes at or below this weight are not sampled.
#define BIOME_ACTIVE_WEIGHT 0.001f

StructuredBuffer<float> biome_weights;

uint get_biome_weight_index(uint2 vertexIndex, uint keyId)
{
    uint localIndex = (vertexIndex.y * rowLength + vertexIndex.x) * TERRAIN_MATERIAL_LAYER_COUNT;
    uint keyOffset = rowLength * rowLength * TERRAIN_MATERIAL_LAYER_COUNT * keyId;
    return keyOffset + localIndex;
}

float3 load_biome_weights(uint2 vertexIndex, uint keyId)
{
    uint index = get_biome_weight_index(vertexIndex, keyId);
    return float3(
        biome_weights[index + 0],
        biome_weights[index + 1],
        biome_weights[index + 2]);
}

// Weights are written per grid vertex, so interpolate all four vertices before blending.
float3 sample_biome_weights(float2 localTerrainUV, uint keyId)
{
    uint2 lower;
    uint2 upper;
    float2 blend;
    get_terrain_grid_sample(localTerrainUV, lower, upper, blend);

    float3 lowerLeft = load_biome_weights(lower, keyId);
    float3 lowerRight = load_biome_weights(uint2(upper.x, lower.y), keyId);
    float3 upperLeft = load_biome_weights(uint2(lower.x, upper.y), keyId);
    float3 upperRight = load_biome_weights(upper, keyId);

    float3 weights = lerp(
        lerp(lowerLeft, lowerRight, blend.x),
        lerp(upperLeft, upperRight, blend.x),
        blend.y);
    weights = max(weights, 0.0f);

    float totalWeight = dot(weights, float3(1.0f, 1.0f, 1.0f));
    // The default biome is the stable fallback when a grid neighborhood contains no biome weight.
    float3 defaultWeights = float3(TERRAIN_MATERIAL_DEFAULT_LAYER == 0, TERRAIN_MATERIAL_DEFAULT_LAYER == 1, TERRAIN_MATERIAL_DEFAULT_LAYER == 2);
    return totalWeight > 1e-6f ? weights / totalWeight : defaultWeights;
}

// Bottom of a gully 1, everywhere else 0.
float get_gully(float erosionMask)
{
    return saturate(-erosionMask);
}

// Steep terrain shows the mountain (rock) material whatever the biome, so cliffs are not
// covered in stretched grass or sand. Erosion gullies count as gentler, so the drainage keeps its
// soil through rock faces. Only the gully half of the mask is used: it reads +1 on flat ground
// as well as on ridges. weights are indexed by biome ID.
float3 apply_slope_rock(float3 weights, float3 terrainNormal, float erosionMask)
{
    float slopeDegrees = degrees(acos(saturate(terrainNormal.y))) - get_gully(erosionMask) * _GullySoilBias;
    float shift = dot(weights, float3(_MountainRockSlope, _PlainsRockSlope, _DesertRockSlope));
    float rock = smoothstep(_SlopeRockStart + shift, max(_SlopeRockEnd, _SlopeRockStart + 0.01f) + shift, slopeDegrees);
    float3 rockWeights = float3(TERRAIN_MATERIAL_ROCK_LAYER == 0, TERRAIN_MATERIAL_ROCK_LAYER == 1, TERRAIN_MATERIAL_ROCK_LAYER == 2);
    return lerp(weights, rockWeights, rock);
}

// Blend weights of the X, Y and Z projections, summing to 1. The offset zeroes the weaker axes, so a
// plane is only sampled where the surface faces it. It must stay below 0.577 (the smallest possible
// largest component of a unit normal) or all three weights could be 0.
float3 get_triplanar_weights(float3 normal)
{
    float3 weights = pow(saturate(abs(normal) - _TriplanarBlendOffset), _TriplanarBlendExponent);
    return weights / (weights.x + weights.y + weights.z);
}

// Snow where the final climate is cold enough, kept off steep faces. temperature comes from the
// terrain texture (-1 cold, 1 hot), so the snow line follows altitude and latitude. Slopes facing
// the sun count as warmer and shaded ones as colder; gullies collect snow. 0..1.
float get_snow(float temperature, float3 terrainNormal, float erosionMask)
{
    float2 sunDirection;
    sincos(radians(_SnowSunAzimuth), sunDirection.x, sunDirection.y);
    temperature += _SnowSunExposure * dot(terrainNormal.xz, sunDirection) - _SnowGullyFill * get_gully(erosionMask);
    float cold = 1.0f - smoothstep(_SnowTemperature - _SnowBlend, _SnowTemperature + _SnowBlend, temperature);
    float slopeDegrees = degrees(acos(saturate(terrainNormal.y)));
    return cold * (1.0f - smoothstep(_SnowMaxSlope - 10.0f, _SnowMaxSlope, slopeDegrees));
}

// Two decorrelated values in [0, 1) per lattice point: Dave Hoskins' hash22 (MIT, see the notice at the top of this file).
float2 hash22(float2 p)
{
    float3 p3 = frac(p.xyx * float3(0.1031f, 0.1030f, 0.0973f));
    p3 += dot(p3, p3.yzx + 33.33f);
    return frac((p3.xx + p3.yz) * p3.zy);
}

float2 value_noise2(float2 p)
{
    float2 cell = floor(p);
    float2 f = p - cell;
    float2 u = f * f * (3.0f - 2.0f * f);
    return lerp(
        lerp(hash22(cell), hash22(cell + float2(1.0f, 0.0f)), u.x),
        lerp(hash22(cell + float2(0.0f, 1.0f)), hash22(cell + float2(1.0f, 1.0f)), u.x),
        u.y);
}

// Rotates v counter-clockwise by the angle whose (sin, cos) is given.
float2 rotate_uv(float2 v, float2 sinCos)
{
    return float2(v.x * sinCos.y - v.y * sinCos.x, v.x * sinCos.x + v.y * sinCos.y);
}

// Per-fragment tile offset and rotation that hide texture repetition, both in tile UV. UVs,
// gradients and tangent-space normals must rotate together: sample only through sample_varied
// and sample_varied_normal.
struct TilingVariation
{
    float2 offsetA;
    float2 offsetB;
    float2 rotationA; // (sin, cos)
    float2 rotationB;
    float blend; // 0 = variation A only; only fragments inside a cross-fade pay for a second sample
    float tint;  // low-frequency albedo multiplier
};

TilingVariation get_tiling_variation(float2 detailUV, float scale, float offsetStrength, float blendWidth, float rotation)
{
    float2 noise = value_noise2(detailUV * scale);
    float k = noise.x * _TilingVariationCells;
    float cell = floor(k);
    float width = max(blendWidth, 0.001f);
    float blend = smoothstep(0.5f - width, 0.5f + width, k - cell);

    TilingVariation variation;
    variation.offsetA = sin(float2(3.0f, 7.0f) * cell) * offsetStrength;
    variation.offsetB = sin(float2(3.0f, 7.0f) * (cell + 1.0f)) * offsetStrength;
    // Random angle per cell in [-PI, PI] * rotation.
    float2 angles = (frac(sin(float2(cell, cell + 1.0f) * 12.9898f) * 43758.5453f) * 2.0f - 1.0f) * (PI * rotation);
    sincos(angles.x, variation.rotationA.x, variation.rotationA.y);
    sincos(angles.y, variation.rotationB.x, variation.rotationB.y);
    if (offsetStrength <= 0.0f && rotation <= 0.0f)
        blend = 0.0f;
    if (blend >= 1.0f)
    {
        variation.offsetA = variation.offsetB;
        variation.rotationA = variation.rotationB;
        blend = 0.0f;
    }
    variation.blend = blend;
    variation.tint = 1.0f + _MacroVariationStrength * (noise.y * 2.0f - 1.0f);
    return variation;
}

// Each material has its own variation so it can be tuned to its texture.
struct BiomeVariations
{
    TilingVariation mountain;
    TilingVariation plains;
    TilingVariation desert;
};

// Compute once from the un-parallaxed detail UV and reuse for every detail map so albedo,
// normal and height stay aligned. Biomes without weight are never sampled, so their noise is skipped.
BiomeVariations get_biome_variations(float2 detailUV, float3 weights)
{
    BiomeVariations variations = (BiomeVariations)0;
    [branch]
    if (weights.x > BIOME_ACTIVE_WEIGHT)
        variations.mountain = get_tiling_variation(detailUV, _MountainVariationScale, _MountainVariationOffset, _MountainVariationBlend, _MountainVariationRotation);
    [branch]
    if (weights.y > BIOME_ACTIVE_WEIGHT)
        variations.plains = get_tiling_variation(detailUV, _PlainsVariationScale, _PlainsVariationOffset, _PlainsVariationBlend, _PlainsVariationRotation);
    [branch]
    if (weights.z > BIOME_ACTIVE_WEIGHT)
        variations.desert = get_tiling_variation(detailUV, _DesertVariationScale, _DesertVariationOffset, _DesertVariationBlend, _DesertVariationRotation);
    return variations;
}

// Explicit gradients keep mip selection valid inside the branches that skip unused samples.
// They are the derivatives of the detail UV taken before parallax: the parallax-shifted UV is
// not continuous between pixels, so mips derived from it are noisy and make the surface grainy.
float4 sample_varied(Texture2D tex, float2 uv, float2 dx, float2 dy, TilingVariation variation)
{
    float4 value = tex.SampleGrad(sampler_MountainTex, rotate_uv(uv, variation.rotationA) + variation.offsetA,
        rotate_uv(dx, variation.rotationA), rotate_uv(dy, variation.rotationA));
    [branch]
    if (variation.blend > 0.0f)
    {
        float4 other = tex.SampleGrad(sampler_MountainTex, rotate_uv(uv, variation.rotationB) + variation.offsetB,
            rotate_uv(dx, variation.rotationB), rotate_uv(dy, variation.rotationB));
        value = lerp(value, other, variation.blend);
    }
    return value;
}

// Explicit mip level, for the parallax ray march. Rotation and offset do not change the footprint.
float4 sample_varied_level(Texture2D tex, float2 uv, float lod, TilingVariation variation)
{
    float4 value = tex.SampleLevel(sampler_MountainTex, rotate_uv(uv, variation.rotationA) + variation.offsetA, lod);
    [branch]
    if (variation.blend > 0.0f)
    {
        float4 other = tex.SampleLevel(sampler_MountainTex, rotate_uv(uv, variation.rotationB) + variation.offsetB, lod);
        value = lerp(value, other, variation.blend);
    }
    return value;
}

// A rotated normal map points along the rotated texture axes, so each copy is unpacked and
// rotated back before the two are blended.
float3 unpack_varied_normal(float4 packedNormal, float bumpScale, float2 sinCos)
{
    float3 normal = UnpackNormalScale(packedNormal, bumpScale);
    normal.xy = rotate_uv(normal.xy, float2(-sinCos.x, sinCos.y));
    return normal;
}

float3 sample_varied_normal(Texture2D tex, float2 uv, float2 dx, float2 dy, TilingVariation variation, float bumpScale)
{
    float3 normal = unpack_varied_normal(tex.SampleGrad(sampler_MountainTex, rotate_uv(uv, variation.rotationA) + variation.offsetA,
        rotate_uv(dx, variation.rotationA), rotate_uv(dy, variation.rotationA)), bumpScale, variation.rotationA);
    [branch]
    if (variation.blend > 0.0f)
    {
        float3 other = unpack_varied_normal(tex.SampleGrad(sampler_MountainTex, rotate_uv(uv, variation.rotationB) + variation.offsetB,
            rotate_uv(dx, variation.rotationB), rotate_uv(dy, variation.rotationB)), bumpScale, variation.rotationB);
        normal = lerp(normal, other, variation.blend);
    }
    return normal;
}

#define SAMPLE_BIOME_MAP(tex, biome, variation) \
    sample_varied(tex, TRANSFORM_TEX(detailUV, biome), detailDx * biome##_ST.xy, detailDy * biome##_ST.xy, variation)

#define SAMPLE_BIOME_NORMAL(tex, biome, variation, bumpScale) \
    sample_varied_normal(tex, TRANSFORM_TEX(detailUV, biome), detailDx * biome##_ST.xy, detailDy * biome##_ST.xy, variation, bumpScale)

// Biomes without weight are skipped, so most fragments sample a single material.
float3 sample_textures(float2 detailUV, float2 detailDx, float2 detailDy, BiomeVariations variations, float3 weights)
{
    float3 albedo = 0.0f;
    [branch]
    if (weights.x > BIOME_ACTIVE_WEIGHT)
        albedo += SAMPLE_BIOME_MAP(_MountainTex, _MountainTex, variations.mountain).rgb * _MountainTint.rgb * (variations.mountain.tint * weights.x);
    [branch]
    if (weights.y > BIOME_ACTIVE_WEIGHT)
        albedo += SAMPLE_BIOME_MAP(_PlainsTex, _PlainsTex, variations.plains).rgb * _PlainsTint.rgb * (variations.plains.tint * weights.y);
    [branch]
    if (weights.z > BIOME_ACTIVE_WEIGHT)
        albedo += SAMPLE_BIOME_MAP(_DesertTex, _DesertTex, variations.desert).rgb * _DesertTint.rgb * (variations.desert.tint * weights.z);
    return albedo;
}

// Unpack each map before blending so encoded channel values are never mixed as colors.
float3 sample_normals(float2 detailUV, float2 detailDx, float2 detailDy, BiomeVariations variations, float3 weights)
{
    float3 normal = 0.0f;
    [branch]
    if (weights.x > BIOME_ACTIVE_WEIGHT)
        normal += SAMPLE_BIOME_NORMAL(_MountainNormal, _MountainTex, variations.mountain, _MountainBumpScale) * weights.x;
    [branch]
    if (weights.y > BIOME_ACTIVE_WEIGHT)
        normal += SAMPLE_BIOME_NORMAL(_PlainsNormal, _PlainsTex, variations.plains, _PlainsBumpScale) * weights.y;
    [branch]
    if (weights.z > BIOME_ACTIVE_WEIGHT)
        normal += SAMPLE_BIOME_NORMAL(_DesertNormal, _DesertTex, variations.desert, _DesertBumpScale) * weights.z;
    return normalize(normal);
}

// Unblended height of every biome with weight; skipped biomes return 0.
float3 sample_height_channels(float2 detailUV, float2 detailDx, float2 detailDy, BiomeVariations variations, float3 weights)
{
    float3 heights = 0.0f;
    [branch]
    if (weights.x > BIOME_ACTIVE_WEIGHT)
        heights.x = SAMPLE_BIOME_MAP(_MountainHeight, _MountainTex, variations.mountain).r;
    [branch]
    if (weights.y > BIOME_ACTIVE_WEIGHT)
        heights.y = SAMPLE_BIOME_MAP(_PlainsHeight, _PlainsTex, variations.plains).r;
    [branch]
    if (weights.z > BIOME_ACTIVE_WEIGHT)
        heights.z = SAMPLE_BIOME_MAP(_DesertHeight, _DesertTex, variations.desert).r;
    return heights;
}

// Mip level of a height map for a filter footprint given as log2 of its width in detail UV units.
float get_height_lod(float footprintLod, float4 st, float4 texelSize)
{
    return footprintLod + log2(max(st.x, st.y) * max(texelSize.z, texelSize.w));
}

// Sample and blend height maps for parallax mapping with the fragment's fixed biome weights.
// The mip level is explicit, so biomes that do not contribute are skipped inside the ray march.
float sample_heights(float2 detailUV, float footprintLod, BiomeVariations variations, float3 weights)
{
    float height = 0.0f;
    [branch]
    if (weights.x > BIOME_ACTIVE_WEIGHT)
        height += weights.x * sample_varied_level(_MountainHeight, TRANSFORM_TEX(detailUV, _MountainTex), get_height_lod(footprintLod, _MountainTex_ST, _MountainHeight_TexelSize), variations.mountain).r;
    [branch]
    if (weights.y > BIOME_ACTIVE_WEIGHT)
        height += weights.y * sample_varied_level(_PlainsHeight, TRANSFORM_TEX(detailUV, _PlainsTex), get_height_lod(footprintLod, _PlainsTex_ST, _PlainsHeight_TexelSize), variations.plains).r;
    [branch]
    if (weights.z > BIOME_ACTIVE_WEIGHT)
        height += weights.z * sample_varied_level(_DesertHeight, TRANSFORM_TEX(detailUV, _DesertTex), get_height_lod(footprintLod, _DesertTex_ST, _DesertHeight_TexelSize), variations.desert).r;
    return height;
}

// Height-based blend: the material that stands highest wins instead of the colors being averaged,
// so one biome shows through the gaps of the other. _BlendDepth is the width of the remaining
// soft edge and must stay below 1/3 so a biome without weight resolves to exactly 0.
float3 resolve_height_blend(float3 weights, float3 heights)
{
    // Height only counts where the biome is present, so a zero-weight biome can never win.
    float3 score = weights + _BlendHeightStrength * heights * saturate(weights * 4.0f);
    float cutoff = max(score.x, max(score.y, score.z)) - _BlendDepth;
    float3 blended = max(score - cutoff, 0.0f);
    return blended / dot(blended, float3(1.0f, 1.0f, 1.0f));
}

// Material weights for albedo, normal and surface values. Single-biome fragments return early
// without touching the height maps.
float3 resolve_material_weights(float2 detailUV, float2 detailDx, float2 detailDy, BiomeVariations variations, float3 weights)
{
    [branch]
    if (max(weights.x, max(weights.y, weights.z)) < 1.0f - BIOME_ACTIVE_WEIGHT)
    {
        float3 heights = sample_height_channels(detailUV, detailDx, detailDy, variations, weights);
        weights = resolve_height_blend(weights, heights);
    }
    return weights;
}

float get_blended_parallax_strength(float3 weights)
{
    return weights.x * _MountainHeightScale + weights.y * _PlainsHeightScale + weights.z * _DesertHeightScale;
}

float get_blended_metalic(float3 weights)
{
    return weights.x * _MountainMetallic + weights.y * _PlainsMetallic + weights.z * _DesertMetallic;
}

float get_blended_smoothness(float3 weights)
{
    return weights.x * _MountainSmoothness + weights.y * _PlainsSmoothness + weights.z * _DesertSmoothness;
}

#endif
