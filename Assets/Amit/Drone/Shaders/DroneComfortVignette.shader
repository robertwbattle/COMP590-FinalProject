Shader "BlindSpot/DroneComfortVignette"
{
    Properties
    {
        _Color ("Vignette Color", Color) = (0, 0, 0, 1)
        _Intensity ("Intensity", Range(0, 1)) = 0
        _ApertureRadius ("Aperture Radius", Range(0.05, 1.2)) = 1.0
        _Feather ("Feather Width", Range(0.02, 0.6)) = 0.22
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Overlay+90"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            ZTest Always
            ZWrite Off
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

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

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                half _ApertureRadius;
                half _Feather;
            CBUFFER_END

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
                float2 centered = (input.uv - 0.5) * 2.0;
                float radius = length(centered);
                half mask = smoothstep(_ApertureRadius, _ApertureRadius + max(0.01h, _Feather), (half)radius);
                half alpha = saturate(_Color.a * mask * _Intensity);
                return half4(_Color.rgb, alpha);
            }
            ENDHLSL
        }
    }
}
