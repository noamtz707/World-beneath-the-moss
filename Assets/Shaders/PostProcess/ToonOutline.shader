// Coloured ink outlines from scene depth + normals (used by StylizedRendererFeature).
Shader "Hidden/World Beneath the Moss/Toon Outline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "ToonOutline"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareNormalsTexture.hlsl"

            float _Intensity;
            float _Thickness;
            float4 _LineColor;
            float _SurfaceColorBlend;
            float _SurfaceDarken;
            float _DepthThreshold;
            float _NormalThreshold;
            float _GrazingFix;
            float4 _Fade;   // x start, y end
            float4 _Boil;   // x amount (px), y fps

            float Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float EyeDepth(float2 uv)
            {
                float raw = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    if (raw <= 0.000001) return 1e5; // sky
                #else
                    if (raw >= 0.999999) return 1e5;
                #endif
                return LinearEyeDepth(raw, _ZBufferParams);
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half4 scene = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv);

                float2 texel = _Thickness / _ScreenParams.xy;

                // hand-drawn boil: lines wiggle a few times per second
                if (_Boil.x > 0.0)
                {
                    float frame = floor(_Time.y * _Boil.y);
                    float2 cell = floor(uv * _ScreenParams.xy / 24.0);
                    float2 jitter = float2(Hash12(cell + frame * 1.7), Hash12(cell.yx + frame * 3.1)) - 0.5;
                    uv += jitter * _Boil.x / _ScreenParams.xy;
                }

                float2 o1 = float2( texel.x,  texel.y);
                float2 o2 = float2(-texel.x,  texel.y);

                // depth (Roberts cross on linear eye depth)
                float dc = EyeDepth(uv);
                float d1 = EyeDepth(uv + o1);
                float d2 = EyeDepth(uv - o1);
                float d3 = EyeDepth(uv + o2);
                float d4 = EyeDepth(uv - o2);
                float nearest = min(min(min(d1, d2), min(d3, d4)), dc);
                if (nearest >= 1e5) return scene; // pure sky

                float depthDiff = sqrt(pow(d1 - d2, 2) + pow(d3 - d4, 2));

                // normals
                float3 nc = SampleSceneNormals(uv);
                float3 n1 = SampleSceneNormals(uv + o1);
                float3 n2 = SampleSceneNormals(uv - o1);
                float3 n3 = SampleSceneNormals(uv + o2);
                float3 n4 = SampleSceneNormals(uv - o2);
                float normalDiff = sqrt(dot(n1 - n2, n1 - n2) + dot(n3 - n4, n3 - n4));

                // grazing-angle fix: surfaces seen edge-on change depth fast without being edges
                float3 viewDirWS = normalize(GetCameraPositionWS() - ComputeWorldSpacePosition(uv, SampleSceneDepth(uv), UNITY_MATRIX_I_VP));
                float NdotV = saturate(dot(nc, viewDirWS));
                float grazing = 1.0 + (1.0 - NdotV) * _GrazingFix;

                float depthEdge = step(_DepthThreshold * grazing, depthDiff / max(nearest, 0.01));
                // sky next to geometry = silhouette
                depthEdge = max(depthEdge, step(1e4, max(max(d1, d2), max(d3, d4))) * step(nearest, 1e4));
                float normalEdge = _NormalThreshold > 0.0 ? step(_NormalThreshold, normalDiff) : 0.0;
                float edge = max(depthEdge, normalEdge);

                // fade with distance
                edge *= 1.0 - saturate((nearest - _Fade.x) / max(_Fade.y - _Fade.x, 0.01));

                // coloured ink: darkened surface colour, mixed with the base ink colour
                half3 surfaceInk = scene.rgb * _SurfaceDarken;
                half3 ink = lerp(_LineColor.rgb, surfaceInk * (_LineColor.rgb * 0.5 + 0.5), _SurfaceColorBlend);

                return half4(lerp(scene.rgb, ink, edge * _Intensity), scene.a);
            }
            ENDHLSL
        }
    }
}
