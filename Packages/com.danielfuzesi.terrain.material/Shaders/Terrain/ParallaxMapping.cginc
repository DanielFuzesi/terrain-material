#ifndef PARALLX_MAPPING_INCLUDED
#define PARALLX_MAPPING_INCLUDED

// Linear search step count, picked per pixel between looking straight down and grazing.
#define PARALLAX_MIN_STEPS 8
#define PARALLAX_MAX_STEPS 32
// Offset limiting: keeps the ray length bounded as the view direction approaches the horizon.
#define PARALLAX_OFFSET_BIAS 0.42f
// Fraction of one linear step the height map is filtered over. Larger is smoother, smaller is sharper but noisier.
#define PARALLAX_STEP_FOOTPRINT 0.5f

#include "TextureSampling.cginc"

// Distances from the camera (world units) between which the parallax depth fades to zero.
float _ParallaxFadeStart;
float _ParallaxFadeEnd;

// uvRay is the detail UV offset of the ray at full depth, footprint the filter width in detail UV units.
float2 ParallaxRaymarching(float2 detailUV, float2 uvRay, int steps, float footprint, BiomeVariations variations, float3 biomeWeights)
{
    float stepSize = 1.0f / steps;
    float2 uvDelta = uvRay * stepSize;

    // Filter the height map to the step length so the march cannot skip over thin features.
    // Skipped features are what shows up as grain at grazing angles.
    float heightLod = log2(max(max(footprint, length(uvDelta) * PARALLAX_STEP_FOOTPRINT), 1e-12f));

    float2 uvOffset = 0.0f;
    float stepHeight = 1.0f;
    float surfaceHeight = sample_heights(detailUV, heightLod, variations, biomeWeights);

    float2 prevUVOffset = uvOffset;
    float prevStepHeight = stepHeight;
    float prevSurfaceHeight = surfaceHeight;

    [loop]
    for (int i = 0; i < steps && stepHeight > surfaceHeight; i++)
    {
        prevUVOffset = uvOffset;
        prevStepHeight = stepHeight;
        prevSurfaceHeight = surfaceHeight;

        uvOffset -= uvDelta;
        stepHeight -= stepSize;
        surfaceHeight = sample_heights(detailUV + uvOffset, heightLod, variations, biomeWeights);
    }

    // Bracket the intersection between the last point above the surface and the first one below it.
    float aboveDifference = prevStepHeight - prevSurfaceHeight;
    float belowDifference = surfaceHeight - stepHeight;

    // Linear interpolation inside the bracket so neighbouring pixels do not snap to step layers.
    // No binary search: the height map is already filtered to the step length, so the extra
    // samples per pixel made no visible difference.
    float denominator = aboveDifference + belowDifference;
    float interpolation = denominator > 1e-6f ? saturate(aboveDifference / denominator) : 0.0f;
    return lerp(prevUVOffset, uvOffset, interpolation);
}

// viewDirWS points from the surface to the camera and does not need to be normalized.
void ApplyParallax(inout float2 detailUV, float3 worldPos, float3 normalWS, float3 viewDirWS, float2 detailDx, float2 detailDy, BiomeVariations variations, float3 biomeWeights)
{
    // Fade the depth out instead of cutting it off, so there is no visible ring around the camera.
    float cameraDistance = distance(_WorldSpaceCameraPos, worldPos);
    float fade = 1.0f - smoothstep(_ParallaxFadeStart, max(_ParallaxFadeEnd, _ParallaxFadeStart + 1e-3f), cameraDistance);
    float strength = get_blended_parallax_strength(biomeWeights) * fade;

    if (strength <= 0.0f)
        return;

    // Detail UVs are a planar projection of world XZ, so the ray's UV offset follows directly from
    // the world-space view direction. This avoids the screen-space derivative tangent frame, which
    // is faceted per triangle and unstable at grazing angles.
    float3 viewDir = normalize(viewDirWS);
    float nDotV = saturate(dot(normalWS, viewDir));
    float2 uvRay = viewDir.xz / (nDotV + PARALLAX_OFFSET_BIAS) * strength;

    // More steps at grazing angles where the ray is long, fewer as the effect fades out.
    int steps = max(2, (int)ceil(lerp(PARALLAX_MIN_STEPS, PARALLAX_MAX_STEPS, 1.0f - nDotV) * fade));
    float footprint = sqrt(max(dot(detailDx, detailDx), dot(detailDy, detailDy)));

    detailUV += ParallaxRaymarching(detailUV, uvRay, steps, footprint, variations, biomeWeights);
}

#endif
