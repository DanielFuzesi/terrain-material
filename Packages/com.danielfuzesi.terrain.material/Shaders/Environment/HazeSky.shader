// Skybox whose horizon is the terrain's haze (Atmosphere.cginc), so terrain fading out at the view
// distance meets the same colour in the sky. Cheaper than Skybox/Procedural: no scattering loop.
Shader "Custom/HazeSky"
{
    Properties
    {
        _ZenithColor("Zenith Colour", Color) = (0.24, 0.44, 0.74, 1)
        // Elevation (0 = horizon, 1 = straight up) at which the haze has cleared to the zenith colour.
        _HazeHeight("Haze Height", Range(0.02, 1)) = 0.6
        [HDR] _SunHazeColor("Sun Haze Colour", Color) = (0.9, 0.55, 0.25, 1)
        _SunHazePower("Sun Haze Tightness", Range(1, 64)) = 8
        _SunSize("Sun Size", Range(0.005, 0.2)) = 0.02
        _SunBrightness("Sun Brightness", Range(0, 32)) = 8
    }
    SubShader
    {
        Tags { "Queue" = "Background" "RenderType" = "Background" "PreviewType" = "Skybox" "RenderPipeline" = "UniversalPipeline" }
        Cull Off
        ZWrite Off

        Pass
        {
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Atmosphere.cginc"

            float4 _ZenithColor;
            float _HazeHeight;
            float _SunSize;
            float _SunBrightness;

            struct v2f
            {
                float4 pos : SV_POSITION;
                float3 direction : TEXCOORD0;
            };

            v2f vert(float4 vertex : POSITION)
            {
                v2f o;
                o.pos = TransformObjectToHClip(vertex.xyz);
                o.direction = vertex.xyz;
                return o;
            }

            half4 frag(v2f i) : SV_Target
            {
                float3 direction = normalize(i.direction);
                float3 haze = haze_color(direction);
                // Below the horizon is haze too: that is what shows past the edge of the terrain.
                float clear = smoothstep(0.0f, _HazeHeight, direction.y);
                float3 color = lerp(haze, _ZenithColor.rgb, clear);

                float sunAngle = dot(direction, _MainLightPosition.xyz);
                float disk = smoothstep(1.0f - _SunSize * _SunSize, 1.0f - _SunSize * _SunSize * 0.5f, sunAngle);
                color += _MainLightColor.rgb * (disk * _SunBrightness);
                return half4(color, 1.0f);
            }
            ENDHLSL
        }
    }
}
