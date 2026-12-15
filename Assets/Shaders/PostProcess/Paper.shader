// Procedural paper grain / watercolour finish (used by StylizedRendererFeature).
Shader "Hidden/World Beneath the Moss/Paper"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off ZTest Always Cull Off Blend Off

        Pass
        {
            Name "Paper"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            float _Intensity;
            float4 _PaperColor;
            float4 _PaperParams;  // x grain, y grain scale, z fibers, w edge pigment
            float4 _PaperParams2; // x wobble (px), y border darken, z animation fps

            float Hash(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return frac((p3.x + p3.y) * p3.z);
            }

            float Noise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                            lerp(Hash(i + float2(0, 1)), Hash(i + 1), f.x), f.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, a = 0.5;
                [unroll] for (int i = 0; i < 4; i++) { v += Noise(p) * a; p = p * 2.03 + 17.1; a *= 0.5; }
                return v;
            }

            half3 Scene(float2 uv) { return SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, uv).rgb; }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 px = uv * _ScreenParams.xy;
                float seed = _PaperParams2.z > 0.0 ? floor(_Time.y * _PaperParams2.z) * 13.7 : 0.0;

                // wobbly, bleeding edges
                float2 wob = (float2(Noise(px / 18.0 + seed), Noise(px / 18.0 + 40.0 + seed)) - 0.5) * 2.0;
                float2 suv = uv + wob * _PaperParams2.x / _ScreenParams.xy;
                half4 src = SAMPLE_TEXTURE2D_X(_BlitTexture, sampler_LinearClamp, suv);
                half3 color = src.rgb;

                // pigment pooling at colour edges
                if (_PaperParams.w > 0.0)
                {
                    float2 t = 1.5 / _ScreenParams.xy;
                    half3 gx = Scene(suv + float2(t.x, 0)) - Scene(suv - float2(t.x, 0));
                    half3 gy = Scene(suv + float2(0, t.y)) - Scene(suv - float2(0, t.y));
                    half grad = saturate(length(gx) + length(gy));
                    color *= 1.0 - grad * _PaperParams.w * 0.6;
                }

                // paper grain + fibres
                float2 gp = px / (6.0 * _PaperParams.y) + seed;
                float grain = Fbm(gp) - 0.5;
                float fiber = Noise(float2(px.x / 90.0, px.y / 3.0) + seed) * Noise(float2(px.x / 4.0, px.y / 70.0) - seed) - 0.25;
                float paper = 1.0 + grain * _PaperParams.x * 0.35 + fiber * _PaperParams.z * 0.3;
                color *= paper;
                color *= lerp(half3(1, 1, 1), _PaperColor.rgb, 0.85);

                // worn, darker border
                float2 c = uv * 2.0 - 1.0;
                float border = saturate(max(abs(c.x), abs(c.y)) + (Fbm(px / 60.0) - 0.5) * 0.15);
                border = smoothstep(0.82, 1.02, border);
                color *= 1.0 - border * _PaperParams2.y * 0.6;

                return half4(lerp(src.rgb, color, _Intensity), src.a);
            }
            ENDHLSL
        }
    }
}
