// Unity's built-in Internal-DeferredShading (copyright (c) 2016 Unity Technologies, MIT license), with two changes:
// the player's own light fades as the original's does, in a straight line to black, and never takes a surface above
// the colour of its texture; and its shadows have wide soft edges. Every other light is Unity's own. FlickerLight
// sets the values and explains them; ProjectSettings/GraphicsSettings.asset names this shader in place of the
// built-in one.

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
// the radius of what burns, in metres, by which its shadows are soft
float _PlayerLightSize;

bool IsPlayerLight ()
{
    return abs (_LightPos.w * _PlayerLight.w * _PlayerLight.w - 1.0) < 1e-4;
}

#if defined (SHADOWS_CUBE) && defined (SHADOWS_CUBE_IN_DEPTH_TEX)
// The depths in the shadow map can be read as well as compared with, except on OpenGL, whose samplers do one or the other
#if (defined (SHADER_API_D3D11) || (defined (UNITY_COMPILER_HLSLCC) && defined (SHADOWS_NATIVE))) && !defined (SHADER_API_GLCORE) && !defined (SHADER_API_GLES3)
#define PLAYER_SHADOW_READ_DEPTH
SamplerState sampler_PointClamp;
#endif

#define PLAYER_SHADOW_SEARCH 16
#define PLAYER_SHADOW_SAMPLES 24
// The narrowest and the widest the edge of a shadow is to each side, as seen from the light, in radians
#define PLAYER_SHADOW_NARROW 0.006
#define PLAYER_SHADOW_WIDE 0.25

// How far along the ray through this sample the surface is. The samples are laid on the plane of the surface where that
// is nearer than the point being lit: compared at the point's own distance, a floor would shadow itself.
float PlayerShadowSurface (float3 ray, float3 normal, float facing, float dist)
{
    return dist * (facing < 0.0 ? clamp (facing / min (dot (ray, normal), -1e-4), 0.2, 1.0) : 1.0);
}

// Unity's point light shadows blur by a few millimetres whatever the distance. These are as soft as those of a light of
// some size: sharp where a thing touches what it shadows, and the wider the nearer it is to the light, so that a corner
// the player walks past sweeps no hard line over the room (percentage-closer soft shadows).
half PlayerShadow (float3 fromLight, float3 normal, float2 uv)
{
    float dist = max (length (fromLight), 1e-4);
    float3 dir = fromLight / dist;
    float3 side = normalize (cross (dir, abs (dir.y) < 0.9 ? float3 (0, 1, 0) : float3 (1, 0, 0)));
    float3 up = cross (side, dir);
    float facing = dot (dir, normal);

    // each pixel turns the samples by its own angle: a fine grain in place of bands
    float2 pixel = floor (uv * _ScreenParams.xy);
    float turn = 6.2831853 * frac (52.9829189 * frac (dot (pixel, float2 (0.06711056, 0.00583715))));
    int i;

    #if defined (PLAYER_SHADOW_READ_DEPTH)
    // how far from the light what stands in its way is, on average
    float found = 0.0;
    float total = 0.0;
    UNITY_UNROLL
    for (i = 0; i < PLAYER_SHADOW_SEARCH; ++i)
    {
        // closer together towards the middle, where the narrow edges are, and one in the middle itself
        float away = PLAYER_SHADOW_WIDE * pow (i / (PLAYER_SHADOW_SEARCH - 1.0), 1.5);
        float s, c;
        sincos (i * 2.3999632 + turn, s, c);
        float3 ray = dir + (side * c + up * s) * away;
        float3 a = abs (ray);
        float axis = max (a.x, max (a.y, a.z));
        float surface = PlayerShadowSurface (ray, normal, facing, dist);
        float depth = _ShadowMapTexture.SampleLevel (sampler_PointClamp, ray, 0).r;
        #if defined (UNITY_REVERSED_Z)
        depth = 1.0 - depth;
        #endif
        float blocker = _LightProjectionParams.y / (depth + _LightProjectionParams.x) / axis;
        // it counts if it is in front of the surface, and so near the ray that it hides a part of the light
        float hides = _PlayerLightSize * (surface - blocker) / (blocker * surface);
        if (blocker < (surface - _LightProjectionParams.z / axis) * _LightProjectionParams.w
            && away <= max (hides, PLAYER_SHADOW_NARROW * 2.0))
        {
            found += blocker;
            total += 1.0;
        }
    }
    float blockedAt = found / max (total, 1.0);
    #else
    float total = 1.0;
    float blockedAt = dist * 0.4;
    #endif

    // most of what is seen is lit whole, and needs no more
    float lit = 1.0;
    UNITY_BRANCH
    if (total > 0.0)
    {
        float wide = clamp (_PlayerLightSize * (dist - blockedAt) / (blockedAt * dist), PLAYER_SHADOW_NARROW, PLAYER_SHADOW_WIDE);
        lit = 0.0;
        UNITY_UNROLL
        for (i = 0; i < PLAYER_SHADOW_SAMPLES; ++i)
        {
            float s, c;
            sincos (i * 2.3999632 + turn, s, c);
            float3 ray = dir + (side * c + up * s) * (wide * sqrt ((i + 0.5) / PLAYER_SHADOW_SAMPLES));
            float3 a = abs (ray);
            float axis = max (a.x, max (a.y, a.z));
            // from here as Unity's UnitySampleShadowmap
            float depth = max (0.00001, PlayerShadowSurface (ray, normal, facing, dist) * axis - _LightProjectionParams.z);
            depth = _LightProjectionParams.y / (depth * _LightProjectionParams.w) - _LightProjectionParams.x;
            #if defined (UNITY_REVERSED_Z)
            depth = 1.0 - depth;
            #endif
            lit += UNITY_SAMPLE_TEXCUBE_SHADOW (_ShadowMapTexture, float4 (ray, depth));
        }
        // eased at both ends, where a seam would show if the search missed the first sliver of what is in the way
        lit = smoothstep (0.0, 1.0, lit / PLAYER_SHADOW_SAMPLES);
    }
    return lerp (_LightShadowData.r, 1.0, lit);
}
#endif

half PlayerLightShadow (float3 fromLight, float3 normal, float2 uv, float fadeDist)
{
    #if defined (SHADOWS_CUBE) && defined (SHADOWS_CUBE_IN_DEPTH_TEX)
    return UnityMixRealtimeAndBakedShadows (PlayerShadow (fromLight, normal, uv), UnityDeferredSampleShadowMask (uv),
        UnityComputeShadowFade (fadeDist));
    #else
    return UnityDeferredComputeShadow (fromLight, fadeDist, uv);
    #endif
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
    half shadow = 0.5 + 0.5 * PlayerLightShadow (fromLight, data.normalWorld, uv, fadeDist);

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
