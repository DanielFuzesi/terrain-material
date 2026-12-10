#ifndef ATMOSPHERE_INCLUDED
#define ATMOSPHERE_INCLUDED

// Shared by the terrain and the sky so that distant terrain fades into exactly the colour the sky
// has behind it. Needs URP's Core.hlsl (unity_FogColor, _MainLightPosition) included first.
// ProceduralTerrainShaderGUI writes these two to both materials; they must stay equal.
float4 _SunHazeColor;
float _SunHazePower;

// Haze colour seen along a normalized direction from the camera: the scene's fog colour, glowing
// towards the sun. Black _SunHazeColor leaves plain fog.
float3 haze_color(float3 viewDirection)
{
    float towardsSun = saturate(dot(viewDirection, _MainLightPosition.xyz));
    return unity_FogColor.rgb + _SunHazeColor.rgb * pow(towardsSun, _SunHazePower);
}

#endif
