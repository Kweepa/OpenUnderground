// Unity's built-in Internal-DeferredShading (copyright (c) 2016 Unity Technologies, MIT license), with one change:
// the player's own light fades as the original's does, in a straight line to black, and never takes a surface above
// the colour of its texture. Every other light is Unity's own. FlickerLight sets the values and explains them;
// ProjectSettings/GraphicsSettings.asset names this shader in place of the built-in one.

Shader "Hidden/Game/DeferredShadingPlayerLight" {
Properties {
    _LightTexture0 ("", any) = "" {}
    _LightTextureB0 ("", 2D) = "" {}
    _ShadowMapTexture ("", any) = "" {}
    _SrcBlend ("", Float) = 1
    _DstBlend ("", Float) = 1
}
SubShader {

// Pass 1: Lighting pass
//  LDR case - Lighting encoded into a subtractive ARGB8 buffer
//  HDR case - Lighting additively blended into floating point buffer
Pass {
    ZWrite Off
    Blend [_SrcBlend] [_DstBlend]

CGPROGRAM
#pragma target 3.0
#pragma vertex vert_deferred
#pragma fragment frag
#pragma multi_compile_lightpass
#pragma multi_compile ___ UNITY_HDR_ON

#pragma exclude_renderers nomrt

#include "UnityCG.cginc"
#include "UnityDeferredLibrary.cginc"
#include "UnityPBSLighting.cginc"
#include "UnityStandardUtils.cginc"
#include "UnityGBuffer.cginc"
#include "UnityStandardBRDF.cginc"

sampler2D _CameraGBufferTexture0;
sampler2D _CameraGBufferTexture1;
sampler2D _CameraGBufferTexture2;

#if defined (POINT)
// x: the brightness near the eye, 0 to 1; y: how far it stays so, in metres; z: 1 / (black - y); w: the range of the
// player's light, by which this pass knows it from the others
float4 _PlayerLight;
// x: how much the angle of a surface to the light darkens it, 0 as the original, not at all, 1 as Unity's lights;
// y: what the brightness is multiplied by to make up for it; z: how far before and after black the line to it is
// rounded, a share of its length; w: the share of the grey sheen laid on what is not metal
float4 _PlayerLightShade;
// z of _PlayerLight for the walls and the doors, which are seen further; their materials have a smoothness of 2 / 255
// (FlickerLight.WallSmoothness)
float _PlayerLightWalls;
// the pool of light round what burns. x: how much brighter it is, 0 for no pool; y: 1 / the square of the distance from
// the light at which that is halved; z: 1 / the distance at which it ends; w: the most the light may reach, 1 being the
// texture's own colour
float4 _PlayerLightPool;
// rgb: the colour of the light; a: how much of the colours is seen, 0 only greys
float4 _PlayerLightTint;

bool IsPlayerLight ()
{
    return abs (_LightPos.w * _PlayerLight.w * _PlayerLight.w - 1.0) < 1e-4;
}

half4 PlayerLight (UnityStandardData data, UnityLight light, float3 wpos, float2 uv, float fadeDist)
{
    float3 fromEye = wpos - _WorldSpaceCameraPos;
    float d = length (fromEye);
    // 1 up to y, then a straight line to 0, its end rounded by a parabola that meets it at z before and touches 0 at z after
    float slope = abs (data.smoothness * 255.0 - 2.0) < 0.5 ? _PlayerLightWalls : _PlayerLight.z;
    float left = min (1.0, 1.0 - (d - _PlayerLight.y) * slope);
    float soft = _PlayerLightShade.z;
    float rounded = max (0.0, left + soft);
    half ramp = _PlayerLight.x * (left > soft ? left : rounded * rounded / (4.0 * soft));
    half facing = saturate (dot (data.normalWorld, light.dir));
    half angle = lerp (1.0, facing, _PlayerLightShade.x);
    float3 fromLight = wpos - _LightPos.xyz;
    // the pool: weaker from its middle outwards and on what does not face it, and gone within the last 15% of its width,
    // which is the edge that is seen
    float squared = dot (fromLight, fromLight);
    half edge = smoothstep (0.0, 0.15, 1.0 - sqrt (squared) * _PlayerLightPool.z);
    half pool = 1.0 + _PlayerLightPool.x * edge * (0.4 + 0.6 * facing) / (1.0 + squared * _PlayerLightPool.y);
    // half as dark as Unity's: the player had two lights, and the one at his feet cast none and lit the other's shadows
    half shadow = 0.5 + 0.5 * UnityDeferredComputeShadow (fromLight, fadeDist, uv);

    // the texture's own colour, from what the Standard shader leaves of it: the diffuse part, and a metal's specular
    half3 plain = unity_ColorSpaceDielectricSpec.rgb;
    half rest = unity_ColorSpaceDielectricSpec.a;
    half3 colour = data.diffuseColor / rest + saturate ((data.specularColor - plain) / rest);

    // the sheen is a grey of a texture's middling brightness, so that it dulls the colours and leaves the view as bright
    half metal = saturate ((SpecularStrength (data.specularColor) - plain.r) / rest);
    colour = lerp (saturate (colour), 0.25, _PlayerLightShade.w * (1.0 - metal));

    half3 lit = colour * _PlayerLightTint.rgb * (min (ramp * angle * pool * _PlayerLightShade.y, _PlayerLightPool.w) * shadow);

    // a metal keeps its gleam
    UnityIndirect none;
    UNITY_INITIALIZE_OUTPUT (UnityIndirect, none);
    light.color = _PlayerLightTint.rgb * (ramp * shadow * metal);
    lit += UNITY_BRDF_PBS (half3 (0, 0, 0), data.specularColor, 1 - SpecularStrength (data.specularColor),
        data.smoothness, data.normalWorld, -normalize (fromEye), light, none).rgb;
    half grey = dot (lit, half3 (0.3, 0.59, 0.11));
    lit = lerp (half3 (grey, grey, grey), lit, _PlayerLightTint.a);
    // what would pass the brightest the screen shows is taken down whole, not channel by channel, which washes it out
    lit /= max (1.0, max (lit.r, max (lit.g, lit.b)));
    return half4 (lit, 1);
}
#endif

half4 CalculateLight (unity_v2f_deferred i)
{
    float3 wpos;
    float2 uv;
    float atten, fadeDist;
    UnityLight light;
    UNITY_INITIALIZE_OUTPUT(UnityLight, light);
    UnityDeferredCalculateLightParams (i, wpos, uv, light.dir, atten, fadeDist);

    light.color = _LightColor.rgb * atten;

    // unpack Gbuffer
    half4 gbuffer0 = tex2D (_CameraGBufferTexture0, uv);
    half4 gbuffer1 = tex2D (_CameraGBufferTexture1, uv);
    half4 gbuffer2 = tex2D (_CameraGBufferTexture2, uv);
    UnityStandardData data = UnityStandardDataFromGbuffer(gbuffer0, gbuffer1, gbuffer2);

    #if defined (POINT)
    if (IsPlayerLight ())
    {
        return PlayerLight (data, light, wpos, uv, fadeDist);
    }
    #endif

    float3 eyeVec = normalize(wpos-_WorldSpaceCameraPos);
    half oneMinusReflectivity = 1 - SpecularStrength(data.specularColor.rgb);

    UnityIndirect ind;
    UNITY_INITIALIZE_OUTPUT(UnityIndirect, ind);
    ind.diffuse = 0;
    ind.specular = 0;

    half4 res = UNITY_BRDF_PBS (data.diffuseColor, data.specularColor, oneMinusReflectivity, data.smoothness, data.normalWorld, -eyeVec, light, ind);

    return res;
}

#ifdef UNITY_HDR_ON
half4
#else
fixed4
#endif
frag (unity_v2f_deferred i) : SV_Target
{
    half4 c = CalculateLight(i);
    #ifdef UNITY_HDR_ON
    return c;
    #else
    return exp2(-c);
    #endif
}

ENDCG
}


// Pass 2: Final decode pass.
// Used only with HDR off, to decode the logarithmic buffer into the main RT
Pass {
    ZTest Always Cull Off ZWrite Off
    Stencil {
        ref [_StencilNonBackground]
        readmask [_StencilNonBackground]
        // Normally just comp would be sufficient, but there's a bug and only front face stencil state is set (case 583207)
        compback equal
        compfront equal
    }

CGPROGRAM
#pragma target 3.0
#pragma vertex vert
#pragma fragment frag
#pragma exclude_renderers nomrt

#include "UnityCG.cginc"

sampler2D _LightBuffer;
struct v2f {
    float4 vertex : SV_POSITION;
    float2 texcoord : TEXCOORD0;
};

v2f vert (float4 vertex : POSITION, float2 texcoord : TEXCOORD0)
{
    v2f o;
    o.vertex = UnityObjectToClipPos(vertex);
    o.texcoord = texcoord.xy;
#ifdef UNITY_SINGLE_PASS_STEREO
    o.texcoord = TransformStereoScreenSpaceTex(o.texcoord, 1.0f);
#endif
    return o;
}

fixed4 frag (v2f i) : SV_Target
{
    return -log2(tex2D(_LightBuffer, i.texcoord));
}
ENDCG
}

}
Fallback Off
}
