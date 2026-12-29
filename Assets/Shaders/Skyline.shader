// The skyline past the freeway. Its towers stand past the end of the haze, which would take them away altogether from most streets:
// here the haze takes only a share of them, most at their feet, and their lit windows carry through it. One sun, no shadows, a little sky in the glass.
Shader "StreetEmpire/Skyline"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _EmissionMap ("Windows", 2D) = "white" {}
        [HDR] _EmissionColor ("Glow", Color) = (0, 0, 0, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Clear ("Seen through the haze", Range(0, 1)) = 0.42
        _Carry ("Windows through the haze", Range(0, 1)) = 0.7
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "IgnoreProjector" = "True" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);
        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half4 _EmissionColor;
            half _Smoothness;
            half _Clear;
            half _Carry;
        CBUFFER_END
        struct Attributes { float4 positionOS : POSITION; float3 normalOS : NORMAL; float2 uv : TEXCOORD0; };
        struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; float3 positionWS : TEXCOORD1; float3 normalWS : TEXCOORD2; float fog : TEXCOORD3; };
        Varyings vert(Attributes i)
        {
            Varyings o; o.positionWS = TransformObjectToWorld(i.positionOS.xyz); o.positionCS = TransformWorldToHClip(o.positionWS);
            o.normalWS = TransformObjectToWorldNormal(i.normalOS); o.uv = TRANSFORM_TEX(i.uv, _BaseMap); o.fog = ComputeFogFactor(o.positionCS.z); return o;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            half4 frag(Varyings i) : SV_Target
            {
                half3 n = normalize(i.normalWS); half3 view = normalize(GetWorldSpaceViewDir(i.positionWS)); Light sun = GetMainLight();
                half3 base = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, i.uv).rgb * _BaseColor.rgb;
                half3 color = base * (sun.color * saturate(dot(n, sun.direction)) + SampleSH(n));
                half glass = _Smoothness * _Smoothness * lerp(0.22h, 0.8h, Pow4(1.0h - saturate(dot(n, view))));
                color = lerp(color, GlossyEnvironmentReflection(reflect(-view, n), 0.35h, 1.0h), glass);
                half3 windows = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, i.uv).rgb * _EmissionColor.rgb;
                half seen = 1.0h, lit = 1.0h;
                #if defined(FOG_LINEAR) || defined(FOG_EXP) || defined(FOG_EXP2)
                half haze = ComputeFogIntensity(i.fog), up = lerp(0.4h, 1.0h, saturate(i.positionWS.y / 70.0h));
                seen = max(haze, _Clear * up); lit = max(haze, _Carry * up); color = lerp(unity_FogColor.rgb, color, seen);
                #endif
                return half4(color + windows * lit, 1.0h);
            }
            ENDHLSL
        }
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half frag(Varyings i) : SV_Target { return i.positionCS.z; }
            ENDHLSL
        }
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            half4 frag(Varyings i) : SV_Target { return half4(normalize(i.normalWS), 0.0h); }
            ENDHLSL
        }
    }
}
