Shader "BlindSpot/DroneReticle"
{
    Properties
    {
        _Color ("Reticle Color", Color) = (0.85, 0.96, 1.0, 0.9)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Overlay+50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "DroneReticle"
            Tags { "LightMode" = "UniversalForward" }
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionHCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 centered = input.uv - float2(0.5, 0.5);
                float r = length(centered);
                float aa = max(fwidth(r), 0.01);

                // Crisp small ring + center aim dot
                float ring = (1.0 - smoothstep(0.035 - aa, 0.035 + aa, abs(r - 0.36)));
                float dotMask = 1.0 - smoothstep(0.08 - aa, 0.08 + aa, r);
                float mask = saturate(max(ring, dotMask));

                clip(mask - 0.01);
                return half4(_Color.rgb, _Color.a * mask);
            }
            ENDHLSL
        }
    }
}
