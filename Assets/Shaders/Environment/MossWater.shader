// Stylized URP water based on the MiniGolf water shader's shore foam.
// - Smooth depth gradient (shallow -> deep), no bands, no surface lines.
// - Shore foam where the water touches meshes; its edge surges in and out over time
//   (same moving-noise logic as MiniGolf/Water), drawn with hard, anti-aliased toon edges.
// - Contact outline so floating objects (lily pads, leaves) get a moving white rim.
// - Foam is emissive (Foam Emission Intensity) and glows with Bloom.
// Requirements: URP Asset -> "Depth Texture" ON.
Shader "World Beneath the Moss/Water"
{
    Properties
    {
        [Header(Appearance)]
        _DeepColor ("Deep Color", Color) = (0.05, 0.40, 0.66, 1)
        _ShallowColor ("Shallow Color", Color) = (0.19, 0.78, 0.80, 1)
        _WaterOpacity ("Water Opacity", Range(0, 1)) = 0.87
        _DepthGradient ("Depth Gradient Distance", Range(0.05, 10)) = 2.5
        _DepthSmoothness ("Depth Gradient Smoothness", Range(0.5, 4)) = 1.6

        [Header(Waves)]
        _PatternScale ("Pattern Scale", Range(0.1, 30)) = 3.2
        _WaveSpeed ("Wave Speed", Range(0, 4)) = 1.05
        _WaveHeight ("Wave Height", Range(0, 0.5)) = 0.008
        _WaveDirection ("Wave Direction", Range(-180, 180)) = 0
        _PrimaryWaveSize ("Primary Wave Size", Range(0.2, 4)) = 1
        _RippleSize ("Ripple Size", Range(0.2, 4)) = 1
        _RippleSpeed ("Ripple Speed", Range(0, 4)) = 1
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.35

        [Header(Foam)]
        [HDR] _FoamColor ("Foam Color", Color) = (0.96, 1, 1, 1)
        _FoamEmission ("Foam Emission Intensity", Range(0, 10)) = 0.5
        _FoamWidth ("Foam Width", Range(0, 4)) = 0.32
        _FoamAmount ("Foam Amount", Range(0, 3)) = 0.4
        _FoamScale ("Foam Scale", Range(0.1, 4)) = 1
        _FoamSpeed ("Foam Speed", Range(0, 4)) = 1.05
        _FoamSurgeMin ("Foam Surge Min", Range(0, 1)) = 0.35
        _FoamSurgeMax ("Foam Surge Max", Range(1, 3)) = 1.3
        _FoamCutoff ("Foam Cutoff (breakup)", Range(0, 1)) = 0

        [Header(Floating Object Outline)]
        _OutlineWidth ("Outline Width (world units)", Range(0, 0.5)) = 0.07
        _OutlineHeight ("Counts As Touching Within (height)", Range(0.01, 1)) = 0.2

        [Header(Cartoon Shadow)]
        _ShadowColor ("Shadow Color", Color) = (0.05, 0.25, 0.55, 1)
        _ShadowStrength ("Shadow Strength", Range(0, 1)) = 0.3
        _ShadowEdge ("Shadow Edge Softness", Range(0.01, 0.5)) = 0.08
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Transparent"
            "Queue" = "Transparent-10"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }

            Blend SrcAlpha OneMinusSrcAlpha, One OneMinusSrcAlpha
            ZWrite Off
            ZTest LEqual
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE _MAIN_LIGHT_SHADOWS_SCREEN
            #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float4 _DeepColor;
                float4 _ShallowColor;
                float _WaterOpacity;
                float _DepthGradient;
                float _DepthSmoothness;

                float _PatternScale;
                float _WaveSpeed;
                float _WaveHeight;
                float _WaveDirection;
                float _PrimaryWaveSize;
                float _RippleSize;
                float _RippleSpeed;
                float _RippleStrength;

                float4 _FoamColor;
                float _FoamEmission;
                float _FoamWidth;
                float _FoamAmount;
                float _FoamScale;
                float _FoamSpeed;
                float _FoamSurgeMin;
                float _FoamSurgeMax;
                float _FoamCutoff;

                float _OutlineWidth;
                float _OutlineHeight;

                float4 _ShadowColor;
                float _ShadowStrength;
                float _ShadowEdge;
            CBUFFER_END

            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                half   fogFactor  : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float CellHash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 position)
            {
                float2 cell = floor(position);
                float2 f = frac(position);
                f = f * f * (3.0 - 2.0 * f);
                return lerp(
                    lerp(CellHash(cell), CellHash(cell + float2(1, 0)), f.x),
                    lerp(CellHash(cell + float2(0, 1)), CellHash(cell + 1), f.x),
                    f.y);
            }

            float3 ApplyWaves(float3 world)
            {
                float2 p = world.xz / max(_PatternScale, 0.05);
                float t = _Time.y * _WaveSpeed;
                float angle = radians(_WaveDirection);
                float2 waveP = float2(dot(p, float2(cos(angle), -sin(angle))),
                                      dot(p, float2(sin(angle), cos(angle))));
                float longWave = ValueNoise(waveP * (0.75 / max(_PrimaryWaveSize, 0.05)) + t * float2(0.36, 0.14));
                float shortWave = ValueNoise(waveP * (1.55 / max(_RippleSize, 0.05)) + t * _RippleSpeed * float2(-0.21, 0.27));
                float wave = lerp(longWave, shortWave, saturate(_RippleStrength));
                world.y += (wave * 2.0 - 1.0) * _WaveHeight;
                return world;
            }

            Varyings Vert(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = ApplyWaves(TransformObjectToWorld(input.positionOS));
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            // World position of the opaque geometry behind a screen UV.
            float3 SceneWorldPosition(float2 uv, out bool hasGeometry)
            {
                float rawDepth = SampleSceneDepth(uv);
            #if UNITY_REVERSED_Z
                hasGeometry = rawDepth > 0.000001;
                float deviceDepth = rawDepth;
            #else
                hasGeometry = rawDepth < 0.999999;
                float deviceDepth = lerp(UNITY_NEAR_CLIP_VALUE, 1.0, rawDepth);
            #endif
                return ComputeWorldSpacePosition(uv, deviceDepth, UNITY_MATRIX_I_VP);
            }

            // Hard toon edge with a pixel-wide anti-aliased transition.
            float ToonEdge(float edge, float x)
            {
                float aa = max(fwidth(x) * 0.85, 0.0005);
                return smoothstep(edge - aa, edge + aa, x);
            }

            half4 ShadeWater(float3 world, float2 uv)
            {
                float2 p = world.xz / max(_PatternScale, 0.05);
                float2 foamP = p * _FoamScale;
                float foamTime = _Time.y * _FoamSpeed;

                // the surge noise that makes the foam edge move in and out (MiniGolf logic)
                float surge = ValueNoise(foamP * 2.15 + float2(-foamTime * 0.68, foamTime * 0.48));
                float foamReach = max(0.0, _FoamWidth * _FoamAmount);
                float foamEdge = foamReach * lerp(_FoamSurgeMin, _FoamSurgeMax, surge);

                float shore = 0.0;
                float depth = 1e4;
                bool hasGeometry;
                float3 submerged = SceneWorldPosition(uv, hasGeometry);
                if (hasGeometry)
                {
                    depth = max(0.0, world.y - submerged.y);

                    float shoreBand = 1.0 - ToonEdge(foamEdge, depth);
                    float edgeBreak = smoothstep(_FoamCutoff - 0.06, _FoamCutoff + 0.06, surge);
                    float nearContact = 1.0 - smoothstep(0.0, max(foamReach * 0.45, 0.001), depth);
                    float breakup = lerp(1.0, max(nearContact, edgeBreak), smoothstep(0.0, 0.12, _FoamCutoff));
                    shore = shoreBand * breakup * step(0.001, foamReach);
                }

                // moving white rim around floating objects (uses the same surge, so it breathes too)
                if (_OutlineWidth > 0.0)
                {
                    float eyeDepth = max(-TransformWorldToView(world).z, 0.01);
                    float radiusWorld = _OutlineWidth * lerp(_FoamSurgeMin, _FoamSurgeMax, surge);
                    float2 radius = radiusWorld / eyeDepth * float2(UNITY_MATRIX_P[0][0], UNITY_MATRIX_P[1][1]) * 0.5;
                    // a flat ring on the water looks like a squashed ellipse from an angle:
                    // shrink the vertical screen radius by how steeply we look down at the surface
                    float3 viewDir = GetWorldSpaceNormalizeViewDir(world);
                    radius.y *= max(abs(viewDir.y), 0.15);
                    [unroll] for (int i = 0; i < 8; i++)
                    {
                        float a = i * 0.785398;
                        float2 tapUV = uv + float2(cos(a), sin(a)) * radius;
                        bool tapGeo;
                        float3 tapWorld = SceneWorldPosition(tapUV, tapGeo);
                        float h = tapWorld.y - world.y;
                        shore = max(shore, (tapGeo && h > -foamEdge && h < _OutlineHeight) ? 1.0 : 0.0);
                    }
                }

                // smooth depth gradient
                float depth01 = saturate(depth / max(_DepthGradient, 0.001));
                float shallows = pow(1.0 - depth01, _DepthSmoothness);
                shallows = shallows * shallows * (3.0 - 2.0 * shallows);
                float3 waterColor = lerp(_DeepColor.rgb, _ShallowColor.rgb, shallows);

                float foam = saturate(shore * _FoamColor.a);
                float3 color = lerp(waterColor, _FoamColor.rgb, foam);

                if (_ShadowStrength > 0.0)
                {
                    float lit = GetMainLight(TransformWorldToShadowCoord(world)).shadowAttenuation;
                    float inShadow = 1.0 - smoothstep(0.5 - _ShadowEdge, 0.5 + _ShadowEdge, lit);
                    color = lerp(color, color * _ShadowColor.rgb * 2.0, inShadow * _ShadowStrength);
                }

                color += _FoamColor.rgb * foam * _FoamEmission; // emissive foam

                return half4(color, lerp(saturate(_WaterOpacity), 1.0, foam));
            }

            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = GetNormalizedScreenSpaceUV(input.positionCS);
                half4 color = ShadeWater(input.positionWS, uv);
                color.rgb = MixFog(color.rgb, input.fogFactor);
                return color;
            }
            ENDHLSL
        }
    }
    FallBack Off
}
