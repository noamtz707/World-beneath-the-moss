// Distance + height fog with colour gradients (used by StylizedRendererFeature).
Shader "Hidden/World Beneath the Moss/Stylized Fog"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "StylizedFog"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float _Intensity;
            float4 _NearColor;
            float4 _FarColor;
            float4 _FogParams;    // x start, y end, z exponent, w max density
            float _FogSteps;
            float4 _HeightColor;
            float4 _HeightParams; // x base height, y falloff, z density
            float _SkyFog;

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool sky = raw <= 0.000001;
                #else
                    bool sky = raw >= 0.999999;
                    raw = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, raw);
                #endif

                if (sky)
                {
                    half3 skyCol = lerp(scene.rgb, _FarColor.rgb, _SkyFog * _Intensity);
                    return half4(skyCol, scene.a);
                }

                float3 worldPos = ComputeWorldSpacePosition(uv, raw, UNITY_MATRIX_I_VP);
                float dist = distance(worldPos, GetCameraPositionWS());

                float f = saturate((dist - _FogParams.x) / max(_FogParams.y - _FogParams.x, 0.01));
                f = pow(f, _FogParams.z);
                if (_FogSteps > 0.5) f = ceil(f * _FogSteps - 0.001) / _FogSteps;
                f *= _FogParams.w;

                half3 fogCol = lerp(_NearColor.rgb, _FarColor.rgb, f);
                half3 color = lerp(scene.rgb, fogCol, f * _Intensity);

                // low fog filling the void under the islands
                float h = saturate((_HeightParams.x - worldPos.y) / max(_HeightParams.y, 0.01));
                h = h * h * (3.0 - 2.0 * h) * _HeightParams.z;
                color = lerp(color, _HeightColor.rgb, h * _Intensity);

                return half4(color, scene.a);
            }
            ENDHLSL
        }
    }
}
