// Characters. One material, SRP batcher (every material value sits in UnityPerMaterial).
// Cloth is matte: a soft wrap and a very wide, very dim specular, so a tee, a hoodie, or denim does not read as vinyl.
// Night adds a cool rim, a warm lamp-side bounce, and the nearest storefront color. Those three are global
// values (CharacterNight). They are not extra lights. URP's visible light cap is already full.
// Light layers match URP Lit, so a light aimed only at cars does not land on a person.
// DepthNormals matches URP Lit so Ultra SSAO still sees these meshes.
Shader "StreetEmpire/Character"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _BumpMap ("Normal", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Range(0, 2)) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.08
        _SpecWeight ("Spec Weight", Range(0, 0.2)) = 0.035
    }
    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "Queue" = "Geometry"
            "IgnoreProjector" = "True"
            "UniversalMaterialType" = "Lit"
        }
        LOD 200

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #pragma multi_compile _ _LIGHT_LAYERS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Smoothness;
                half _SpecWeight;
            CBUFFER_END

            // Scene wide. Not per material, so every character still batches together.
            float _SE_Night;
            float _SE_CharMipBias;
            float4 _SE_RimColor;
            float4 _SE_LampPos;
            float4 _SE_LampColor;
            float4 _SE_NeonPos;
            float4 _SE_NeonColor;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS : TEXCOORD2;
                float3 tangentWS : TEXCOORD3;
                float3 bitangentWS : TEXCOORD4;
                float fog : TEXCOORD5;
            };

            Varyings vert(Attributes input)
            {
                Varyings o;
                VertexPositionInputs pos = GetVertexPositionInputs(input.positionOS.xyz);
                VertexNormalInputs nrm = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                o.positionCS = pos.positionCS;
                o.positionWS = pos.positionWS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.normalWS = nrm.normalWS;
                o.tangentWS = nrm.tangentWS;
                o.bitangentWS = nrm.bitangentWS;
                o.fog = ComputeFogFactor(pos.positionCS.z);
                return o;
            }

            // Side of the body that faces a world point, fading with distance. A bounce, not a real light.
            half3 Bounce(float3 positionWS, float3 n, float3 albedo, float4 pos, float4 col)
            {
                float3 to = pos.xyz - positionWS;
                float dist = length(to);
                float fall = saturate(1.0 - dist * pos.w);
                fall *= fall;
                float3 dir = to / max(dist, 1e-4);
                half side = saturate(dot(n, dir));
                return albedo * col.rgb * (col.a * side * fall);
            }

            half3 ClothLight(half3 albedo, float3 n, float3 viewDir, Light light, half specPower, half specWeight)
            {
                // wrap keeps the terminator soft. Cotton does not cut to black on a hard half.
                // 0.15, down from 0.45: at 0.45 the side away from the light stayed a third lit and the folds went flat
                const half wrap = 0.15;
                half nd = saturate((dot(n, light.direction) + wrap) / (1.0 + wrap));
                half3 lc = light.color * (light.distanceAttenuation * light.shadowAttenuation);
                half3 diff = albedo * lc * nd;
                float3 hv = normalize(light.direction + viewDir);
                half spec = pow(saturate(dot(n, hv)), specPower) * specWeight;
                return diff + lc * spec;
            }

            half4 frag(Varyings input) : SV_Target
            {
                float bias = _SE_CharMipBias;
                half3 albedo = SAMPLE_TEXTURE2D_BIAS(_BaseMap, sampler_BaseMap, input.uv, bias).rgb * _BaseColor.rgb;
                half3 nTS = UnpackNormalScale(SAMPLE_TEXTURE2D_BIAS(_BumpMap, sampler_BumpMap, input.uv, bias), _BumpScale);
                float3 n = normalize(TransformTangentToWorld(nTS, half3x3(input.tangentWS, input.bitangentWS, input.normalWS)));   // a short normal reads as an edge everywhere
                float3 viewDir = GetWorldSpaceNormalizeViewDir(input.positionWS);

                half specPower = lerp(6.0, 48.0, saturate(_Smoothness));
                half specWeight = _SpecWeight * saturate(_Smoothness);

                #if defined(_LIGHT_LAYERS)
                uint meshRenderingLayers = GetMeshRenderingLayer();
                #endif

                float4 shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                Light mainLight = GetMainLight(shadowCoord);
                half3 color = half3(0, 0, 0);
                // Same check as URP Lit: a light whose rendering layer misses this mesh adds nothing.
                #if defined(_LIGHT_LAYERS)
                if (IsMatchingLightLayer(mainLight.layerMask, meshRenderingLayers))
                #endif
                    color += ClothLight(albedo, n, viewDir, mainLight, specPower, specWeight);

                #if defined(_ADDITIONAL_LIGHTS)
                // The renderer is Forward+ (GraphicsSetup), where GetAdditionalLightsCount is 0 and the lights come from the
                // screen's clusters: the directional ones in a loop of their own, then the rest through LIGHT_LOOP_BEGIN,
                // as in URP's Lighting.hlsl. Without this no lamp, storefront, moon or fill ever reached a person.
                InputData inputData = (InputData)0;   // the name LIGHT_LOOP_BEGIN reads
                inputData.positionWS = input.positionWS;
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                #if USE_CLUSTER_LIGHT_LOOP
                [loop] for (uint d = 0u; d < min(URP_FP_DIRECTIONAL_LIGHTS_COUNT, MAX_VISIBLE_LIGHTS); d++)
                {
                    Light sky = GetAdditionalLight(d, input.positionWS);
                    #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(sky.layerMask, meshRenderingLayers))
                    #endif
                        color += ClothLight(albedo, n, viewDir, sky, specPower, specWeight);
                }
                #endif
                uint count = GetAdditionalLightsCount();
                LIGHT_LOOP_BEGIN(count)
                    Light add = GetAdditionalLight(lightIndex, input.positionWS);
                    #if defined(_LIGHT_LAYERS)
                    if (IsMatchingLightLayer(add.layerMask, meshRenderingLayers))
                    #endif
                        color += ClothLight(albedo, n, viewDir, add, specPower, specWeight);
                LIGHT_LOOP_END
                #endif

                color += albedo * SampleSH(n);

                half night = saturate(_SE_Night);
                // Cool sky catch. Power 7 (was 3) stays on the silhouette instead of washing a sleeve or a leg.
                // Upper hemisphere: the sky hits the cap and the shoulders, not the sides and soles of dark jeans.
                // Dark cloth keeps less of it, so denim, a black cap, and dark hair do not grow a chalk halo.
                // _SE_RimColor.a is the clock from CharacterNight (twilight at 20:24, a whisper from 21:00). It is
                // not multiplied by _SE_Night: that value is already near 1 by 19:10, which was the sunset glare.
                half fres = pow(saturate(1.0 - dot(n, viewDir)), 7.0);
                half hemi = pow(saturate(n.y * 0.5 + 0.5), 2.0);
                half albedoLuma = dot(albedo, half3(0.2126, 0.7152, 0.0722));
                half albedoW = lerp(0.35, 1.0, saturate(albedoLuma * 2.0));
                color += _SE_RimColor.rgb * (fres * _SE_RimColor.a * hemi * albedoW);
                color += Bounce(input.positionWS, n, albedo, _SE_LampPos, _SE_LampColor) * night;
                color += Bounce(input.positionWS, n, albedo, _SE_NeonPos, _SE_NeonColor) * night;

                color = MixFog(color, input.fog);
                return half4(color, 1);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex ShadowVert
            #pragma fragment ShadowFrag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct ShadowAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
            };

            struct ShadowVaryings
            {
                float4 positionCS : SV_POSITION;
            };

            ShadowVaryings ShadowVert(ShadowAttributes input)
            {
                ShadowVaryings o;
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if _CASTING_PUNCTUAL_LIGHT_SHADOW
                float3 lightDirectionWS = normalize(_LightPosition - positionWS);
                #else
                float3 lightDirectionWS = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDirectionWS));
                #if UNITY_REVERSED_Z
                positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                return o;
            }

            half4 ShadowFrag(ShadowVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthVert
            #pragma fragment DepthFrag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct DepthAttributes { float4 positionOS : POSITION; };
            struct DepthVaryings { float4 positionCS : SV_POSITION; };

            DepthVaryings DepthVert(DepthAttributes input)
            {
                DepthVaryings o;
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return o;
            }

            half4 DepthFrag(DepthVaryings input) : SV_Target { return 0; }
            ENDHLSL
        }

        // Ultra SSAO reads this pass. Packing matches URP Lit on 17.3 (oct when that keyword is on, else the
        // world normal, with the cloth normal map). Rendering layers go out on the second target when URP asks.
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back
            HLSLPROGRAM
            #pragma target 3.0
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_BaseMap);
            SAMPLER(sampler_BaseMap);
            TEXTURE2D(_BumpMap);
            SAMPLER(sampler_BumpMap);

            CBUFFER_START(UnityPerMaterial)
                float4 _BaseMap_ST;
                float4 _BumpMap_ST;
                half4 _BaseColor;
                half _BumpScale;
                half _Smoothness;
                half _SpecWeight;
            CBUFFER_END

            struct DepthNormalAttributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float4 tangentOS : TANGENT;
                float2 uv : TEXCOORD0;
            };

            struct DepthNormalVaryings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                half3 normalWS : TEXCOORD1;
                half4 tangentWS : TEXCOORD2;
            };

            DepthNormalVaryings DepthNormalsVertex(DepthNormalAttributes input)
            {
                DepthNormalVaryings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                VertexNormalInputs normalInput = GetVertexNormalInputs(input.normalOS, input.tangentOS);
                output.normalWS = half3(normalInput.normalWS);
                float sign = input.tangentOS.w * float(GetOddNegativeScale());
                output.tangentWS = half4(normalInput.tangentWS.xyz, sign);
                return output;
            }

            void DepthNormalsFragment(
                DepthNormalVaryings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
            )
            {
                #if defined(_GBUFFER_NORMALS_OCT)
                float3 normalWS = normalize(input.normalWS);
                float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                half3 packedNormalWS = PackFloat2To888(remappedOctNormalWS);
                outNormalWS = half4(packedNormalWS, 0.0);
                #else
                float sgn = input.tangentWS.w;
                float3 bitangent = sgn * cross(input.normalWS.xyz, input.tangentWS.xyz);
                half3 normalTS = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, input.uv), _BumpScale);
                float3 normalWS = TransformTangentToWorld(normalTS, half3x3(input.tangentWS.xyz, bitangent, input.normalWS.xyz));
                outNormalWS = half4(NormalizeNormalPerPixel(normalWS), 0.0);
                #endif

                #ifdef _WRITE_RENDERING_LAYERS
                outRenderingLayers = EncodeMeshRenderingLayer();
                #endif
            }
            ENDHLSL
        }
    }
    FallBack "Universal Render Pipeline/Lit"
}
