// Ghost body shader for URP: semitransparent, emissive, fresnel rim, optional pulse.
// Use it on the ghost's body mesh only; other parts (e.g. the backpack) keep their own materials.
Shader "World Beneath the Moss/Ghost Character"
{
    Properties
    {
        [Header(Base)]
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Base Color", Color) = (1, 1, 1, 1)

        [Header(Ghost Body)]
        _BodyTint ("Body Tint", Color) = (0.75, 1, 0.95, 1)
        _BodyAlpha ("Body Opacity", Range(0, 1)) = 0.45
        [HDR] _EmissionColor ("Emission Color", Color) = (0.6, 1, 0.9, 1)
        _EmissionIntensity ("Emission Intensity", Range(0, 10)) = 0.6
        _BodyLighting ("Lighting Influence", Range(0, 1)) = 0.35
        [Toggle] _BodyZWrite ("Write Depth (hides inner faces)", Float) = 1
        [Enum(UnityEngine.Rendering.CullMode)] _BodyCull ("Cull", Float) = 2

        [Header(Fresnel Rim)]
        [HDR] _RimColor ("Rim Color", Color) = (0.7, 1, 0.95, 1)
        _RimPower ("Rim Power", Range(0.5, 8)) = 2.5
        _RimIntensity ("Rim Intensity", Range(0, 10)) = 1.5
        _RimOpacity ("Rim Adds Opacity", Range(0, 1)) = 0.5

        [Header(Pulse)]
        _PulseSpeed ("Pulse Speed", Range(0, 10)) = 1.5
        _PulseAmount ("Pulse Amount (0 = steady)", Range(0, 1)) = 0

        [Header(Shadows)]
        [Toggle] _BodyCastsShadow ("Cast Shadow", Float) = 0
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        TEXTURE2D(_BaseMap); SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;

            half4 _BodyTint;
            half _BodyAlpha;
            half4 _EmissionColor;
            half _EmissionIntensity;
            half _BodyLighting;
            half _BodyZWrite;
            half _BodyCull;

            half4 _RimColor;
            half _RimPower;
            half _RimIntensity;
            half _RimOpacity;

            half _PulseSpeed;
            half _PulseAmount;

            half _BodyCastsShadow;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "GhostBody"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite [_BodyZWrite]
            Cull [_BodyCull]

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                float2 uv         : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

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

            half4 frag(Varyings input, bool isFrontFace : SV_IsFrontFace) : SV_Target
            {
                half4 tex = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, input.uv) * _BaseColor;
                half3 albedo = tex.rgb * _BodyTint.rgb;

                float3 N = normalize(input.normalWS);
                N = isFrontFace ? N : -N;
                float3 V = GetWorldSpaceNormalizeViewDir(input.positionWS);

                // soft wrapped lighting so the ghost never goes fully dark
                Light light = GetMainLight();
                half wrapped = saturate(dot(N, light.direction) * 0.5h + 0.5h);
                half3 lit = albedo * (light.color * wrapped + SampleSH(N));
                half3 color = lerp(albedo, lit, _BodyLighting);

                half pulse = 1.0h + sin(_Time.y * _PulseSpeed * 6.2831853h) * _PulseAmount;

                color += albedo * _EmissionColor.rgb * _EmissionIntensity * pulse;

                half rim = pow(1.0h - saturate(dot(N, V)), _RimPower);
                color += _RimColor.rgb * rim * _RimIntensity * pulse;

                half alpha = saturate(_BodyAlpha * tex.a * _BodyTint.a + rim * _RimOpacity);

                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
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
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"

            float3 _LightDirection;
            float3 _LightPosition;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS   : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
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
                return o;
            }

            half4 frag(Varyings input) : SV_Target
            {
                clip(_BodyCastsShadow - 0.5h);
                return 0;
            }
            ENDHLSL
        }
    }

    FallBack Off
}
