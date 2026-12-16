// Stylized toon lit shader for URP (environment + props).
// Stepped main-light shading with coloured shadows, toon rim light, ambient from the scene,
// received shadows folded into the light steps. Uses _BaseMap/_BaseColor so materials can be
// switched from URP Lit / Simple Lit without losing their textures.
Shader "World Beneath the Moss/Toon Lit"
{
    Properties
    {
        [Header(Surface)]
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        _Saturation ("Saturation", Range(0, 2)) = 1.15
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Toon Lighting)]
        [IntRange] _Steps ("Light Steps", Range(1, 4)) = 2
        _StepSmoothness ("Step Edge Softness", Range(0.001, 0.3)) = 0.03
        _ShadowThreshold ("Shadow Threshold", Range(-1, 1)) = 0
        _ShadowColor ("Shadow Color (tint)", Color) = (0.62, 0.66, 0.80, 1)
        _LitColor ("Lit Color (tint)", Color) = (1.05, 1.0, 0.92, 1)
        _AmbientStrength ("Ambient Strength", Range(0, 2)) = 0.9
        _ReceiveShadowStrength ("Received Shadow Strength", Range(0, 1)) = 1

        [Header(Rim)]
        [HDR] _RimColor ("Rim Color", Color) = (1, 0.97, 0.85, 1)
        _RimAmount ("Rim Amount", Range(0, 1)) = 0.72
        _RimSoftness ("Rim Softness", Range(0.001, 0.3)) = 0.03
        _RimStrength ("Rim Strength", Range(0, 2)) = 0.35
        [Toggle] _RimLitSideOnly ("Rim Only On Lit Side", Float) = 1

        [Header(Emission)]
        [HDR] _EmissionColor ("Emission Color", Color) = (0, 0, 0, 1)
        _EmissionIntensity ("Emission Intensity", Range(0, 20)) = 1
        [NoScaleOffset] _EmissionMap ("Emission Mask (RGB)", 2D) = "white" {}
        _EmissionAlbedoTint ("Tint Emission By Albedo", Range(0, 1)) = 1

        [Header(Bloom Control)]
        _BloomLimit ("Brightness Limit (0 = off)", Range(0, 4)) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            "Queue" = "Geometry"
            "UniversalMaterialType" = "Unlit"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);
        TEXTURE2D(_EmissionMap); SAMPLER(sampler_EmissionMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _Saturation;
            half _AlphaClip;
            half _Cutoff;
            half _Cull;

            half _Steps;
            half _StepSmoothness;
            half _ShadowThreshold;
            half4 _ShadowColor;
            half4 _LitColor;
            half _AmbientStrength;
            half _ReceiveShadowStrength;

            half4 _RimColor;
            half _RimAmount;
            half _RimSoftness;
            half _RimStrength;
            half _RimLitSideOnly;

            half4 _EmissionColor;
            half _EmissionIntensity;
            half _EmissionAlbedoTint;
            half _BloomLimit;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            float2 uv         : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        half4 SampleAlbedo(float2 uv)
        {
            half4 c = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv) * _BaseColor;
            #if defined(_ALPHATEST_ON)
                clip(c.a - _Cutoff);
            #endif
            return c;
        }
        ENDHLSL

        // ------------------------------------------------------------------
        Pass
        {
            Name "ToonForward"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                float3 normalWS   : TEXCOORD2;
                half   fogFactor  : TEXCOORD3;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(o.positionWS);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                o.fogFactor = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            // quantise a 0..1 light value into _Steps hard bands:
            // 0 stays in shadow, any light jumps to the first band, full light reaches 1
            half ToonRamp(half x)
            {
                half steps = max(_Steps, 1.0h);
                half scaled = saturate(x) * steps;
                half band = min(floor(scaled), steps - 1.0h);
                half edge = smoothstep(0.0h, max(_StepSmoothness * steps, 0.001h), scaled - band);
                return saturate((band + edge) / steps);
            }

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                half4 albedo = SampleAlbedo(input.uv);
                half grey = dot(albedo.rgb, half3(0.299h, 0.587h, 0.114h));
                albedo.rgb = max(lerp(grey.xxx, albedo.rgb, _Saturation), 0.0h);

                float3 N = normalize(input.normalWS);
                N = isFrontFace ? N : -N;
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);

                Light light = GetMainLight(TransformWorldToShadowCoord(input.positionWS));
                half shadow = lerp(1.0h, light.shadowAttenuation, _ReceiveShadowStrength);

                // light amount with a movable terminator; received shadows folded in before quantising
                half NdotL = dot(N, light.direction);
                half lightValue = saturate((NdotL - _ShadowThreshold) / max(1.0h - _ShadowThreshold, 0.01h)) * shadow;
                half ramp = ToonRamp(lightValue);

                half3 tint = lerp(_ShadowColor.rgb, _LitColor.rgb, ramp);
                half3 color = albedo.rgb * tint * lerp(1.0h, light.color, ramp);

                // ambient (sky / probes), also stylised
                half3 ambient = SampleSH(N) * _AmbientStrength;
                #if defined(_SCREEN_SPACE_OCCLUSION)
                    float2 ssUV = GetNormalizedScreenSpaceUV(input.positionCS);
                    ambient *= SampleAmbientOcclusion(ssUV);
                #endif
                color += albedo.rgb * ambient * (1.0h - ramp * 0.5h);

                // toon rim
                half rimDot = 1.0h - saturate(dot(N, V));
                half rim = smoothstep(_RimAmount - _RimSoftness, _RimAmount + _RimSoftness, rimDot);
                rim *= lerp(1.0h, ramp, _RimLitSideOnly);
                color += _RimColor.rgb * rim * _RimStrength * albedo.rgb;

                // emission: keeps the texture's detail by tinting with the albedo, masked by the emission map
                half3 emissionMask = SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, input.uv).rgb;
                half3 emissionTint = lerp(1.0h, albedo.rgb, _EmissionAlbedoTint);
                color += _EmissionColor.rgb * _EmissionIntensity * emissionMask * emissionTint;

                // optional brightness cap (keeps hue) so this object stays out of the Bloom
                half peak = max(color.r, max(color.g, color.b));
                if (_BloomLimit > 0.0h && peak > _BloomLimit) color *= _BloomLimit / peak;

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0h);
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                float3 positionWS = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = TransformObjectToWorldNormal(input.normalOS);
                #if defined(_CASTING_PUNCTUAL_LIGHT_SHADOW)
                    float3 lightDir = normalize(_LightPosition - positionWS);
                #else
                    float3 lightDir = _LightDirection;
                #endif
                float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionWS, normalWS, lightDir));
                #if UNITY_REVERSED_Z
                    positionCS.z = min(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #else
                    positionCS.z = max(positionCS.z, UNITY_NEAR_CLIP_VALUE);
                #endif
                o.positionCS = positionCS;
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                SampleAlbedo(input.uv);
                return 0;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_instancing

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half frag(Varyings input) : SV_Target
            {
                SampleAlbedo(input.uv);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        // ------------------------------------------------------------------
        // Needed for SSAO and for the outline pass (camera normals texture).
        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma shader_feature_local _ALPHATEST_ON
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Packing.hlsl"

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv         : TEXCOORD0;
                float3 normalWS   : TEXCOORD1;
            };

            Varyings vert(Attributes input)
            {
                Varyings o = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                o.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                o.normalWS = TransformObjectToWorldNormal(input.normalOS);
                o.uv = TRANSFORM_TEX(input.uv, _BaseMap);
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                SampleAlbedo(input.uv);
                float3 normalWS = normalize(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remapped = saturate(octNormalWS * 0.5 + 0.5);
                    return half4(PackFloat2To888(remapped), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack Off
}
