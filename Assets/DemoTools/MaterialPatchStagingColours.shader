// Demo pass for the showcase: the patch's leaves in the shared staging colours (colour ramp and shading), drawn over
// the terrain material with opacity _StagingOpacity, so the demo can crossfade from the staging look to the material.
Shader "DanielFuzesi/Terrain Material/Patch Staging Colours"
{
    Properties
    {
        _StagingOpacity ("Opacity", Range(0, 1)) = 1
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual
            // Same leaves and tessellation as the terrain material; the small bias keeps rounding differences between
            // the two shaders from hiding this pass.
            Offset 0, -1
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma target 5.0
            #pragma vertex leaf_vert
            #pragma hull leaf_hull
            #pragma domain leaf_domain
            #pragma fragment leaf_frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.danielfuzesi.terrain.quadtree/Shaders/QuadTree/TerrainLeafStages.hlsl"
            #include "Assets/TerrainStaging/Shaders/StagingColourRamp.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _StagingOpacity;
            CBUFFER_END

            struct LeafFragmentInput
            {
                float4 positionCS : SV_POSITION;
                float2 terrainUV : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                nointerpolation uint key_id : TEXCOORD2;
            };

            VS_OUTPUT leaf_vert(appdata v)
            {
                return terrain_leaf_vertex(v);
            }

            [domain("quad")]
            [outputcontrolpoints(4)]
            [outputtopology("triangle_cw")]
            [partitioning("integer")]
            [patchconstantfunc("CalculateTessellationFactors")]
            HS_OUTPUT leaf_hull(InputPatch<VS_OUTPUT, 4> patchVS, uint id : SV_OutputControlPointID)
            {
                return terrain_leaf_hull(patchVS, id);
            }

            [domain("quad")]
            LeafFragmentInput leaf_domain(TessellationFactors f, float2 uv : SV_DomainLocation, OutputPatch<HS_OUTPUT, 4> patch)
            {
                LeafFragmentInput o;
                float2 texUV;
                float3 worldPos = terrain_leaf_domain_position(patch, uv, texUV);
                o.positionCS = TransformWorldToHClip(worldPos);
                o.terrainUV = texUV;
                o.worldPos = worldPos;
                o.key_id = (uint)patch[0].key_id;
                return o;
            }

            float4 leaf_frag(LeafFragmentInput i) : SV_Target
            {
                // The stored leaf normal: the one the material's slope rock uses, so rock lies in the same places.
                float3 n = unpack_terrain_normal(SampleTerrainHeightNormal(i.terrainUV, i.key_id).xy);
                float3 col = staging_ramp_albedo(i.worldPos.y, n);
                Light l = GetMainLight();
                return float4(staging_shade(col, n, l.direction, l.color), _StagingOpacity);
            }
            ENDHLSL
        }
    }
}
