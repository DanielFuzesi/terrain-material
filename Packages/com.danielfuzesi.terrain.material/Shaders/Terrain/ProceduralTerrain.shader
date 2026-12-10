Shader "Custom/ProceduralTerrain"
{
    Properties
    {
        // Layout, labels and grouping live in ProceduralTerrainShaderGUI; no [Header]/[Space] here.
        [KeywordEnum(Off, White, Normal, Erosion)] _DebugMode("Debug Mode", Float) = 0
        [Toggle] _USE_PARALLAX_MAPPING ("Use parallax mapping?", Integer) = 0
        // Parallax depth fades to zero between these camera distances (world units).
        _ParallaxFadeStart ("Parallax Fade Start", Float) = 100
        _ParallaxFadeEnd ("Parallax Fade End", Float) = 250
        // World-space size represented by one texture UV unit before each biome texture's tiling.
        _TextureWorldSize("Texture World Size", Float) = 1000
        // Steep ground also projects the textures along world X and Z so they do not stretch down cliffs.
        [Toggle] _USE_TRIPLANAR_MAPPING ("Use triplanar mapping?", Integer) = 0
        // Subtracted from each axis before blending: higher narrows the blend and keeps side samples off gentler slopes.
        _TriplanarBlendOffset("Triplanar Blend Offset", Range(0, 0.5)) = 0.25
        _TriplanarBlendExponent("Triplanar Blend Exponent", Range(1, 8)) = 4
        // Slope angles in degrees between which the mountain (rock) material replaces the biome's own.
        _SlopeRockStart("Slope Rock Start Angle", Range(0, 90)) = 35
        _SlopeRockEnd("Slope Rock End Angle", Range(0, 90)) = 50
        // Snow covers ground whose final temperature (-1 cold, 1 hot) is below Snow Temperature, so it
        // follows altitude and latitude. -1.5 turns it off. Steeper than Snow Max Slope stays bare.
        _SnowTemperature("Snow Temperature", Range(-1.5, 1)) = -0.75
        _SnowBlend("Snow Blend", Range(0.001, 0.5)) = 0.08
        _SnowMaxSlope("Snow Max Slope", Range(0, 90)) = 55
        _SnowColor("Snow Colour", Color) = (0.9, 0.92, 0.95, 1)
        // Direction the sun shines from over a day, degrees from +Z towards +X. Slopes facing it count
        // as warmer by Snow Sun Exposure (climate units), shaded slopes as colder.
        _SnowSunAzimuth("Snow Sun Azimuth", Range(0, 360)) = 180
        _SnowSunExposure("Snow Sun Exposure", Range(0, 0.5)) = 0.1
        // Climate units gullies count as colder, so snow lingers in them below the snow line.
        _SnowGullyFill("Snow Gully Fill", Range(0, 0.5)) = 0.1

        // Degrees removed from the slope at the bottom of erosion gullies before the rock test.
        _GullySoilBias("Gully Soil Bias", Range(0, 30)) = 12
        // Albedo multiplier at the bottom of erosion gullies, where sediment collects.
        _SedimentColor("Sediment Colour", Color) = (0.62, 0.56, 0.48, 1)
        _SedimentStrength("Sediment Strength", Range(0, 1)) = 0.75

        // Hills shade the ground behind them (horizon tangent baked per vertex against the sun's elevation).
        _TerrainShadowStrength("Terrain Shadow Strength", Range(0, 1)) = 1
        // Half-width of the shadow edge, as a tangent: 0.06 is about 3.5 degrees of sun elevation.
        _TerrainShadowSoftness("Terrain Shadow Softness", Range(0.005, 0.3)) = 0.06
        // Lets sunlight reach past 90 degrees, so crests do not end in a hard line.
        _LightWrap("Light Wrap", Range(0, 1)) = 0.25
        // Fill light on everything the sun does not reach. Multiplied by the ground colour.
        _ShadeColor("Shade Colour", Color) = (0.1, 0.14, 0.22, 1)
        // Darkens ambient light at the bottom of erosion gullies.
        _GullyOcclusion("Gully Occlusion", Range(0, 1)) = 0.4

        // Terrain is fully haze at the distance the quadtree always covers (or the camera far plane,
        // if nearer); the fade starts at Horizon Fade Start of that distance.
        _HorizonFadeStart("Horizon Fade Start", Range(0, 0.95)) = 0.6
        // Added to the fog colour when looking towards the sun. Kept equal on the sky material.
        [HDR] _SunHazeColor("Sun Haze Colour", Color) = (0.9, 0.55, 0.25, 1)
        _SunHazePower("Sun Haze Tightness", Range(1, 64)) = 8

        // Width of the soft edge left between two materials after the height-based blend.
        _BlendDepth("Blend Depth", Range(0.01, 0.3)) = 0.1
        // How strongly each material's height map breaks up the border between biomes.
        _BlendHeightStrength("Blend Height Strength", Range(0, 1)) = 0.5

        // Number of distinct tile offsets across the noise range. 0 disables the breakup.
        _TilingVariationCells("Variation Cells", Range(0, 16)) = 8
        _MacroVariationStrength("Macro Tint Strength", Range(0, 0.5)) = 0.08

        _MountainTint("Tint", Color) = (0.5, 0.5, 0.5, 1)
        _MountainTex("Main Texture", 2D) = "white" {}
        [NoScaleOffset] _MountainNormal("Normal Texture", 2D) = "bump" {}
        [NoScaleOffset] _MountainHeight ("Parallax Height Texture", 2D) = "black" {}
        _MountainHeightScale ("Parallax Strength", Range(0, 0.1)) = 0
        _MountainBumpScale("Bump Scale", Range(0, 2)) = 1.0
        _MountainSmoothness("Smoothness", Range(0, 1)) = 0.5
        [Gamma] _MountainMetallic("Metallic", Range(0, 1)) = 0.0
        // Degrees added to the global rock slope angles where this biome is.
        _MountainRockSlope("Rock Slope Offset", Range(-30, 30)) = 0
        // Repetition breakup: noise frequency in detail UV units; higher changes the tile offset more often.
        _MountainVariationScale("Repetition Variation Scale", Float) = 40
        // Size of the random tile offset in tile UV.
        _MountainVariationOffset("Repetition Offset Strength", Range(0, 1)) = 1
        // Width of the cross-fade between two offsets. Wider is softer, but more fragments take a second sample.
        _MountainVariationBlend("Repetition Blend Width", Range(0.01, 0.5)) = 0.15
        // Random rotation per patch: 1 = any orientation, 0.1 = up to 18 degrees either way, 0 = none.
        _MountainVariationRotation("Repetition Rotation", Range(0, 1)) = 1

        _PlainsTint("Plains Tint", Color) = (0.5, 0.5, 0.5, 1)
        _PlainsTex("Plains Texture", 2D) = "white" {}
        [NoScaleOffset] _PlainsNormal("Normal Texture", 2D) = "bump" {}
        [NoScaleOffset] _PlainsHeight ("Parallax Height Texture", 2D) = "black" {}
        _PlainsHeightScale ("Parallax Strength", Range(0, 0.1)) = 0
        _PlainsBumpScale("Bump Scale", Range(0, 2)) = 1.0
        _PlainsSmoothness("Smoothness", Range(0, 1)) = 0.5
        [Gamma] _PlainsMetallic("Metallic", Range(0, 1)) = 0.0
        _PlainsRockSlope("Rock Slope Offset", Range(-30, 30)) = 0
        // Repetition breakup: noise frequency in detail UV units; higher changes the tile offset more often.
        _PlainsVariationScale("Repetition Variation Scale", Float) = 40
        // Size of the random tile offset in tile UV.
        _PlainsVariationOffset("Repetition Offset Strength", Range(0, 1)) = 1
        // Width of the cross-fade between two offsets. Wider is softer, but more fragments take a second sample.
        _PlainsVariationBlend("Repetition Blend Width", Range(0.01, 0.5)) = 0.15
        // Random rotation per patch: 1 = any orientation, 0.1 = up to 18 degrees either way, 0 = none.
        _PlainsVariationRotation("Repetition Rotation", Range(0, 1)) = 1

        _DesertTint("Desert Tint", Color) = (0.5, 0.5, 0.5, 1)
        _DesertTex("Desert Texture", 2D) = "white" {}
        [NoScaleOffset] _DesertNormal("Normal Texture", 2D) = "bump" {}
        [NoScaleOffset] _DesertHeight ("Parallax Height Texture", 2D) = "black" {}
        _DesertHeightScale ("Parallax Strength", Range(0, 0.1)) = 0
        _DesertBumpScale("Bump Scale", Range(0, 2)) = 1.0
        _DesertSmoothness("Smoothness", Range(0, 1)) = 0.5
        [Gamma] _DesertMetallic("Metallic", Range(0, 1)) = 0.0
        // Sand stands at up to ~34 degrees, so dune slip faces stay sandy and only cliffs turn to rock.
        _DesertRockSlope("Rock Slope Offset", Range(-30, 30)) = 12
        // Repetition breakup: noise frequency in detail UV units; higher changes the tile offset more often.
        _DesertVariationScale("Repetition Variation Scale", Float) = 40
        // Size of the random tile offset in tile UV.
        _DesertVariationOffset("Repetition Offset Strength", Range(0, 1)) = 1
        // Width of the cross-fade between two offsets. Wider is softer, but more fragments take a second sample.
        _DesertVariationBlend("Repetition Blend Width", Range(0.01, 0.5)) = 0.15
        // Random rotation per patch: 1 = any orientation, 0.1 = up to 18 degrees either way, 0 = none.
        _DesertVariationRotation("Repetition Rotation", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags
        { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }
        LOD 100
        Pass
        {
            Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "UniversalMaterialType" = "Lit"}
            Cull Back
            HLSLPROGRAM

            #pragma multi_compile _CLUSTER_LIGHT_LOOP

            #pragma target 5.0
            #pragma vertex vert_shader
            #pragma hull hull_shader
            #pragma domain domain_shader
            #pragma fragment frag_shader

            // shader_feature so the debug views are stripped from builds that do not use them
            #pragma shader_feature _DEBUGMODE_OFF _DEBUGMODE_WHITE _DEBUGMODE_NORMAL _DEBUGMODE_EROSION
            // Scene fog is the terrain's atmospheric perspective; unused fog modes are stripped from builds.
            #pragma multi_compile_fog
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fragment _ _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma shader_feature _USE_PARALLAX_MAPPING_ON
            #pragma shader_feature _USE_TRIPLANAR_MAPPING_ON

            // Unity provided includes
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            // Leaf building blocks from the quadtree package (ORDER MATTERS): QuadTreeKey and
            // quadtree_position, the leaf layout (plane_size, rowLength, maxTerrainHeight and the grid,
            // normal and texel helpers), the stage structs, the tessellation factors, _TexArray,
            // culled_keys and the vertex, hull and domain helpers.
            #include "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/TerrainLeafStages.hlsl"

            // Material includes (ORDER MATTERS)
            #include "TerrainMaterialLayers.hlsl"
            #include "ShaderStructures.cginc"
            #include "TextureSampling.cginc"
            #include "ParallaxMapping.cginc"
            #include "NormalBlending.cginc"
            #include "../Environment/Atmosphere.cginc"

            // r = erosion ridge (+1) / gully (-1) mask, g = horizon tangent towards the sun. Same layout as _TexArray
            Texture2DArray<float2> _ErosionMaskArray;

            VS_OUTPUT vert_shader(appdata v) {
                return terrain_leaf_vertex(v);
            }

            [domain("quad")]
            [outputcontrolpoints(4)]
            [outputtopology("triangle_cw")]
            [partitioning("integer")]
            [patchconstantfunc("CalculateTessellationFactors")]
            HS_OUTPUT hull_shader(InputPatch<VS_OUTPUT,4> patchVS, uint id : SV_OutputControlPointID) {
                return terrain_leaf_hull(patchVS, id);
            }

            [domain("quad")]
            DS_OUTPUT domain_shader(
            TessellationFactors f,
            float2 uv : SV_DomainLocation,
            OutputPatch<HS_OUTPUT, 4> patch)
            {
                DS_OUTPUT o;

                // Corners, terrain UV and height of the leaf (TerrainLeafStages.hlsl).
                float2 texUV;
                float3 worldPos = terrain_leaf_domain_position(patch, uv, texUV);

                o.pos = TransformWorldToHClip(worldPos);
                o.terrainUV = texUV;
                o.detailUV = worldPos.xz / max(_TextureWorldSize, 0.001f);
                o.worldPos = worldPos;
                o.key_id = patch[0].key_id;
                o.viewDirectionWS = GetWorldSpaceViewDir(worldPos);
                o.fogFactor = ComputeFogFactor(o.pos.z);

                // Per vertex, not per pixel: the haze varies slowly and this keeps it out of the fragment shader.
                float3 toSurface = worldPos - GetCameraPositionWS();
                float viewDistance = length(toSurface);
                o.haze.rgb = haze_color(toSurface / max(viewDistance, 1e-4f));
                // Radial distance is never less than depth, so the fade completes before the far plane clips.
                o.haze.a = smoothstep(_HorizonFadeStart, 1.0f, viewDistance / max(min(terrain_covered_distance, _ProjectionParams.z), 1.0f));

                return o;
            }

            half4 frag_shader(DS_OUTPUT i) : SV_Target
            {
                float3 biomeWeights = sample_biome_weights(i.terrainUV, i.key_id);
                // xy = normal.xz, z = final temperature, w = height
                float4 terrain = SampleTerrainHeightNormal(i.terrainUV, i.key_id);
                float2 erosionSample = _ErosionMaskArray.SampleLevel(terrain_linear_clamp_sampler,
                    float3(get_terrain_texel_center_uv(i.terrainUV), (float)i.key_id), 0);
                float erosionMask = erosionSample.r;
                float sunHorizon = erosionSample.g;
                float3 normal = unpack_terrain_normal(terrain.xy);
                float snow = get_snow(terrain.z, normal, erosionMask);
                biomeWeights = apply_slope_rock(biomeWeights, normal, erosionMask);
                float2 detailDx = ddx(i.detailUV);
                float2 detailDy = ddy(i.detailUV);

                BiomeVariations variations = get_biome_variations(i.detailUV, biomeWeights);

                // Debug views sample no detail maps. They must not sample height maps either: the shared
                // sampler belongs to _MountainTex and fails to compile when that texture is unused.
                #if defined(_DEBUGMODE_WHITE) || defined(_DEBUGMODE_NORMAL) || defined(_DEBUGMODE_EROSION)
                    float3 materialWeights = biomeWeights;
                #else
                    #if _USE_PARALLAX_MAPPING_ON
                        ApplyParallax(i.detailUV, i.worldPos, normal, GetWorldSpaceViewDir(i.worldPos), detailDx, detailDy, variations, biomeWeights);
                    #endif

                    // Parallax marches the linearly blended height field; shading uses the height-resolved weights.
                    float3 materialWeights = resolve_material_weights(i.detailUV, detailDx, detailDy, variations, biomeWeights);
                #endif

                float3 albedo = 1.0f;

                #if defined(_DEBUGMODE_NORMAL)
                    albedo = normal;
                #elif defined(_DEBUGMODE_EROSION)
                    albedo = erosionMask * 0.5f + 0.5f;
                #elif !defined(_DEBUGMODE_WHITE)
                    // RNM, not a screen-space derivative tangent frame: detail UVs are planar world XZ,
                    // so the frame is known analytically and is not faceted per triangle.
                    #if _USE_TRIPLANAR_MAPPING_ON
                        // The XZ projection is the Y plane; the side planes reuse the same samplers with
                        // world ZY / XY as the UV. Parallax and the tiling variation stay those of the Y plane.
                        float3 terrainNormal = normal;
                        float3 triplanar = get_triplanar_weights(terrainNormal);
                        float3 sideUV = i.worldPos / max(_TextureWorldSize, 0.001f);
                        float3 sideDx = ddx(sideUV);
                        float3 sideDy = ddy(sideUV);

                        // Where planes overlap the one whose height map stands highest wins, like biome
                        // borders. A linear mix averages a stretched copy in and blurs the slope; this
                        // costs one height sample per plane and drops the losers' albedo and normal.
                        [branch]
                        if (max(triplanar.x, max(triplanar.y, triplanar.z)) < 1.0f - BIOME_ACTIVE_WEIGHT)
                        {
                            float3 planeHeights = 0.0f;
                            [branch]
                            if (triplanar.x > 0.0f)
                                planeHeights.x = dot(materialWeights, sample_height_channels(sideUV.zy, sideDx.zy, sideDy.zy, variations, materialWeights));
                            [branch]
                            if (triplanar.y > 0.0f)
                                planeHeights.y = dot(materialWeights, sample_height_channels(i.detailUV, detailDx, detailDy, variations, materialWeights));
                            [branch]
                            if (triplanar.z > 0.0f)
                                planeHeights.z = dot(materialWeights, sample_height_channels(sideUV.xy, sideDx.xy, sideDy.xy, variations, materialWeights));
                            triplanar = resolve_height_blend(triplanar, planeHeights);
                        }

                        albedo = 0.0f;
                        normal = 0.0f;
                        [branch]
                        if (triplanar.y > 0.0f)
                        {
                            albedo += triplanar.y * sample_textures(i.detailUV, detailDx, detailDy, variations, materialWeights);
                            normal += triplanar.y * normalize(blend_rnm_normals(terrainNormal,
                                sample_normals(i.detailUV, detailDx, detailDy, variations, materialWeights)));
                        }
                        [branch]
                        if (triplanar.x > 0.0f)
                        {
                            albedo += triplanar.x * sample_textures(sideUV.zy, sideDx.zy, sideDy.zy, variations, materialWeights);
                            // RNM expects the projection axis in y: swizzle in, blend, swizzle back.
                            float3 side = blend_rnm_normals(float3(terrainNormal.z, abs(terrainNormal.x), terrainNormal.y),
                                sample_normals(sideUV.zy, sideDx.zy, sideDy.zy, variations, materialWeights));
                            normal += triplanar.x * normalize(float3(terrainNormal.x < 0.0f ? -side.y : side.y, side.z, side.x));
                        }
                        [branch]
                        if (triplanar.z > 0.0f)
                        {
                            albedo += triplanar.z * sample_textures(sideUV.xy, sideDx.xy, sideDy.xy, variations, materialWeights);
                            float3 side = blend_rnm_normals(float3(terrainNormal.x, abs(terrainNormal.z), terrainNormal.y),
                                sample_normals(sideUV.xy, sideDx.xy, sideDy.xy, variations, materialWeights));
                            normal += triplanar.z * normalize(float3(side.x, side.z, terrainNormal.z < 0.0f ? -side.y : side.y));
                        }
                    #else
                        albedo = sample_textures(i.detailUV, detailDx, detailDy, variations, materialWeights);
                        float3 tex_normal = sample_normals(i.detailUV, detailDx, detailDy, variations, materialWeights);
                        normal = blend_rnm_normals(normal, tex_normal);
                    #endif
                    albedo *= lerp(1.0f, _SedimentColor.rgb, get_gully(erosionMask) * _SedimentStrength);
                    albedo = lerp(albedo, _SnowColor.rgb, snow);
                #endif

                normal = normalize(normal);

                float metalic = get_blended_metalic(materialWeights);
                float smoothness = get_blended_smoothness(materialWeights);

                InputData inputData = (InputData)0;
                inputData.positionWS = i.worldPos;
                inputData.normalWS = normal;
                inputData.viewDirectionWS = normalize(i.viewDirectionWS);
                inputData.positionCS = i.pos;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(i.pos);
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    // URP's transform handles both shadow-atlas and screen-space variants.
                    inputData.shadowCoord = TransformWorldToShadowCoord(inputData.positionWS);
                #else
                    inputData.shadowCoord = float4(0, 0, 0, 0);
                #endif
                inputData.bakedGI = SampleSH(inputData.normalWS);
                inputData.shadowMask = half4(1, 1, 1, 1);

                SurfaceData surfacedata;
                surfacedata.albedo = albedo.rgb;
                surfacedata.specular = 0;
                surfacedata.metallic = metalic;
                surfacedata.smoothness = smoothness;
                surfacedata.normalTS = float3(0, 0, 1);
                surfacedata.emission = 0;
                surfacedata.occlusion = 1.0f - _GullyOcclusion * get_gully(erosionMask);
                surfacedata.alpha = 1;
                surfacedata.clearCoatMask = 0;
                surfacedata.clearCoatSmoothness = 0;

                half4 color = UniversalFragmentPBR(inputData, surfacedata);

                // Correct the sun's contribution after URP's lighting rather than replacing it, so
                // Forward+ and additional lights keep working. No texture samples beyond the shadow map.
                BRDFData brdf;
                InitializeBRDFData(surfacedata, brdf);
                Light sun = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
                // Terrain shadow: lit where the sun stands above the baked horizon, with a penumbra.
                float sunTangent = sun.direction.y / max(length(sun.direction.xz), 1e-4f);
                float lit = lerp(1.0f, smoothstep(sunHorizon - _TerrainShadowSoftness, sunHorizon + _TerrainShadowSoftness, sunTangent),
                    _TerrainShadowStrength);
                float ndl = dot(normal, sun.direction);
                float wrapped = saturate((ndl + _LightWrap) / (1.0f + _LightWrap));
                float reach = sun.distanceAttenuation * sun.shadowAttenuation * lit;
                color.rgb += (lit - 1.0f) * LightingPhysicallyBased(brdf, sun, normal, inputData.viewDirectionWS)
                    + brdf.diffuse * (sun.color * (reach * (wrapped - saturate(ndl))) + _ShadeColor.rgb * (1.0f - wrapped * reach));

                color.rgb = MixFogColor(color.rgb, i.haze.rgb, i.fogFactor);
                color.rgb = lerp(color.rgb, i.haze.rgb, i.haze.a);
                return color;
            }
            ENDHLSL
        }
    }
    CustomEditor "DanielFuzesi.Terrain.Material.Editor.ProceduralTerrainShaderGUI"
}
