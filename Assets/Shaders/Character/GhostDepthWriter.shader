// Invisible helper for transparent characters (the ghost body).
// Writes depth ONLY for the parts below the water level, so the water shader's
// foam / contact outline can detect the character. Draws no colour.
// Add it as an extra material slot on the ghost body's MeshRenderer.
// The water level comes from the global _MossWaterLevel (set by the WaterLevel component).
Shader "World Beneath the Moss/Ghost Depth Writer"
{
    Properties
    {
        _AboveWater ("Also Write Above Water By", Range(0, 0.5)) = 0.02
    }

    SubShader
    {
        Tags
        {
            "RenderPipeline" = "UniversalPipeline"
            "RenderType" = "Opaque"
            // after all normal opaques (so it never hides them), before the skybox and transparents
            "Queue" = "Geometry+450"
        }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float _AboveWater;
        CBUFFER_END

        float _MossWaterLevel;   // global, set by WaterLevel.cs
        float _MossWaterLevelSet; // 1 when a WaterLevel component is active

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS   : NORMAL;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float3 positionWS : TEXCOORD0;
            float3 normalWS   : TEXCOORD1;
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
            return o;
        }

        void ClipAboveWater(float3 positionWS)
        {
            clip(_MossWaterLevelSet - 0.5);
            clip(_MossWaterLevel + _AboveWater - positionWS.y);
        }
        ENDHLSL

        Pass
        {
            Name "DepthWrite"
            Tags { "LightMode" = "UniversalForward" }
            ZWrite On
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(Varyings input) : SV_Target
            {
                ClipAboveWater(input.positionWS);
                return 0;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half frag(Varyings input) : SV_Target
            {
                ClipAboveWater(input.positionWS);
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            half4 frag(Varyings input) : SV_Target
            {
                ClipAboveWater(input.positionWS);
                return half4(normalize(input.normalWS), 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
