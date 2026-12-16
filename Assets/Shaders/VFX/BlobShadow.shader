// Soft round contact shadow under the character (driven by BlobShadow.cs).
Shader "World Beneath the Moss/Blob Shadow"
{
    Properties
    {
        _ShadowColor ("Shadow Color", Color) = (0.12, 0.16, 0.22, 1)
        _Opacity ("Opacity", Range(0, 1)) = 0.45
        _Softness ("Edge Softness", Range(0.01, 1)) = 0.55
        [Toggle] _Toon ("Hard Toon Edge", Float) = 0
        _DepthPull ("Depth Pull (anti-clipping)", Range(0, 1.5)) = 0.5
    }

    SubShader
    {
        // drawn after the water so it also shows on the water surface
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-5" "RenderType" = "Transparent" "IgnoreProjector" = "True" }
        Blend SrcAlpha OneMinusSrcAlpha
        ZWrite Off
        Offset -2, -2
        Cull Off

        Pass
        {
            Name "Blob"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShadowColor;
                half _Opacity, _Softness, _Toon;
                float _DepthPull;
            CBUFFER_END

            // per-renderer fade from BlobShadow.cs (MaterialPropertyBlock)
            float _BlobFade;

            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };

            Varyings vert(Attributes v)
            {
                Varyings o;
                float3 posWS = TransformObjectToWorld(v.positionOS.xyz);
                o.positionCS = TransformWorldToHClip(posWS);
                // pull only the depth toward the camera so bumpy / sloped ground can't poke through
                // (screen position and size stay the same)
                float3 toCam = normalize(GetCameraPositionWS() - posWS);
                float4 pulledCS = TransformWorldToHClip(posWS + toCam * _DepthPull);
                o.positionCS.z = pulledCS.z / pulledCS.w * o.positionCS.w;
                o.uv = v.uv;
                return o;
            }

            half4 frag(Varyings i) : SV_Target
            {
                float r = length(i.uv - 0.5) * 2.0;
                half a = 1.0h - smoothstep(1.0h - _Softness, 1.0h, r);
                if (_Toon > 0.5) a = step(0.5h, a);
                return half4(_ShadowColor.rgb, a * _Opacity * _BlobFade);
            }
            ENDHLSL
        }
    }
    Fallback Off
}
