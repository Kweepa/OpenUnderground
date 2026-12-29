// A bloodstain on the floor. It is written into the G-buffer over the floor, before any light, so it is lit as the floor
// is: by the player's light with its own fading, by every other light, and with their shadows. A transparent material
// is drawn after the lights, by Unity's own ones, and would shine on a dark floor.
//
// The picture holds the relief in red and green (a normal's x and y), how thick the blood is in blue, from the thin
// colour to the thick one, and how much of the floor it hides in alpha.

Shader "Game/BloodStain" {
Properties {
    [NoScaleOffset] _MainTex ("Relief (RG), thickness (B), opacity (A)", 2D) = "black" {}
    _Thin ("Colour where thin", Color) = (0.5, 0.05, 0.04, 1)
    _Thick ("Colour where thick", Color) = (0.2, 0.01, 0.01, 1)
    _Smoothness ("Smoothness", Range(0, 1)) = 0.8
    // the player's light makes only a metal gleam (DeferredShadingPlayerLight): a little of it makes blood look wet
    _Metallic ("Gleam", Range(0, 1)) = 0
    _Relief ("Relief", Range(0, 3)) = 1
}
SubShader {
    Tags { "RenderType"="Opaque" "Queue"="Geometry+10" "ForceNoShadowCasting"="True" "IgnoreProjector"="True" }
    ZWrite Off
    Offset -1, -1

    CGINCLUDE
    #include "UnityPBSLighting.cginc"

    sampler2D _MainTex;
    fixed4 _Thin, _Thick;
    half _Smoothness, _Metallic, _Relief;
    // the ground level with the stain: least x and z, greatest x and z (BloodStain.LevelGround())
    float4 _Ground;

    struct Input {
        float2 uv_MainTex;
        float3 worldPos;
    };

    void surf (Input IN, inout SurfaceOutputStandard o)
    {
        clip (float4 (IN.worldPos.xz - _Ground.xy, _Ground.zw - IN.worldPos.xz));
        half4 blood = tex2D (_MainTex, IN.uv_MainTex);
        half2 slope = (blood.rg * 2.0 - 1.0) * _Relief;
        o.Normal = normalize (half3 (slope, sqrt (saturate (1.0 - dot (slope, slope))) + 0.001));
        o.Albedo = lerp (_Thin.rgb, _Thick.rgb, blood.b);
        o.Metallic = _Metallic;
        o.Smoothness = _Smoothness;
        o.Alpha = blood.a;
    }
    ENDCG

    // The colours: each buffer's alpha is what its blending reads, so here all hold the opacity, and the alpha
    // already in the buffers (occlusion, smoothness) is lowered by it, for the next pass to add the blood's.
    Blend SrcAlpha OneMinusSrcAlpha, Zero OneMinusSrcAlpha
    CGPROGRAM
    #pragma surface surf Standard finalgbuffer:Opacity exclude_path:forward noshadow noforwardadd nometa keepalpha
    #pragma target 3.0

    void Opacity (Input IN, SurfaceOutputStandard o, inout half4 diffuse, inout half4 specular, inout half4 normal, inout half4 emission)
    {
        diffuse.a = o.Alpha;
        specular.a = o.Alpha;
        normal.a = o.Alpha;
        emission.a = o.Alpha;
    }
    ENDCG

    // The buffers' alpha: occlusion and smoothness.
    Blend One One
    ColorMask A
    CGPROGRAM
    #pragma surface surf Standard finalgbuffer:Share exclude_path:forward noshadow noforwardadd nometa keepalpha
    #pragma target 3.0

    void Share (Input IN, SurfaceOutputStandard o, inout half4 diffuse, inout half4 specular, inout half4 normal, inout half4 emission)
    {
        diffuse *= o.Alpha;
        specular *= o.Alpha;
        normal *= o.Alpha;
        emission *= o.Alpha;
    }
    ENDCG
}
FallBack Off
}
