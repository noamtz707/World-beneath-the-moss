// Screen-space light shafts from the sun, occluded by scene depth (used by StylizedRendererFeature).
Shader "Hidden/World Beneath the Moss/God Rays"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "GodRays"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _Intensity;
            float4 _RayColor;
            float4 _SunScreen;   // xy sun uv, z visibility (0..1)
            float4 _RayParams;   // x length, y decay, z sun radius, w bands
            float _Shimmer;

            #define SAMPLES 40

            float SkyMask(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    return raw <= 0.000001 ? 1.0 : 0.0;
                #else
                    return raw >= 0.999999 ? 1.0 : 0.0;
                #endif
            }

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);
                if (_SunScreen.z <= 0.001) return scene;

                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 toSun = _SunScreen.xy - uv;
                float2 stepUV = toSun * _RayParams.x / SAMPLES;
                float jitter = Hash12(uv * _ScreenParams.xy);
                float2 p = uv + stepUV * jitter;

                float illum = 0.0;
                float weight = 1.0;
                [loop] for (int i = 0; i < SAMPLES; i++)
                {
                    float2 sp = saturate(p);
                    float2 fromSun = (sp - _SunScreen.xy) * float2(aspect, 1.0);
                    float nearSun = saturate(1.0 - length(fromSun) / _RayParams.z);
                    illum += SkyMask(sp) * nearSun * nearSun * weight;
                    weight *= _RayParams.y;
                    p += stepUV;
                }
                illum /= SAMPLES * 0.35;

                // slow angular shimmer so the shafts feel alive
                float angle = atan2(toSun.y, toSun.x * aspect);
                float shimmer = 1.0 - _Shimmer * 0.5 * (0.5 + 0.5 * sin(angle * 23.0 + _Time.y * 0.7) * sin(angle * 9.0 - _Time.y * 0.4));
                illum *= shimmer;

                if (_RayParams.w > 0.5) illum = floor(illum * _RayParams.w + 0.5) / _RayParams.w;

                half3 rays = _RayColor.rgb * illum * _Intensity * _SunScreen.z;
                return half4(scene.rgb + rays * (1.0 - SkyMask(uv) * 0.5), scene.a);
            }
            ENDHLSL
        }
    }
}
