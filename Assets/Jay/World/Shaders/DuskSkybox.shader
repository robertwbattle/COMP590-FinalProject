Shader "BlindSpot/Jay/DuskSkybox"
{
    Properties
    {
        _ZenithColor ("Zenith", Color) = (0.12, 0.18, 0.32, 1)
        _HorizonColor ("Horizon", Color) = (0.66, 0.43, 0.36, 1)
        _GroundColor ("Below Horizon", Color) = (0.20, 0.17, 0.23, 1)
        _SunColor ("Sun", Color) = (1, 0.70, 0.43, 1)
        _SunDirection ("Direction Toward Sun", Vector) = (0, 0.15, 1, 0)
    }
    SubShader
    {
        Tags { "Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox" "RenderPipeline"="UniversalPipeline" }
        Cull Off ZWrite Off
        Pass
        {
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_instancing
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            CBUFFER_START(UnityPerMaterial)
                half4 _ZenithColor;
                half4 _HorizonColor;
                half4 _GroundColor;
                half4 _SunColor;
                float4 _SunDirection;
            CBUFFER_END
            struct Attributes
            {
                float3 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 direction : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };
            Varyings Vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS);
                output.direction = input.positionOS;
                return output;
            }
            half4 Frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float3 direction = normalize(input.direction);
                half altitude = saturate(direction.y);
                half3 sky = lerp(_HorizonColor.rgb, _ZenithColor.rgb, sqrt(altitude));
                sky = lerp(sky, _GroundColor.rgb, saturate(-direction.y * 12.0));
                float alignment = saturate(dot(direction, normalize(_SunDirection.xyz)));
                half halo = pow(alignment, 128.0) * 0.10h;
                half disk = smoothstep(0.99988, 0.99996, alignment);
                sky += _SunColor.rgb * (halo + disk);
                return half4(sky, 1);
            }
            ENDHLSL
        }
    }
}
