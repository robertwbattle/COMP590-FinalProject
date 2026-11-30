Shader "BlindSpot/ThroughWallSilhouette"
{
    Properties
    {
        _CoreColor ("Core Color", Color) = (1.0, 0.42, 0.06, 0.45)
        _RimColor ("Rim Color", Color) = (1.0, 0.92, 0.28, 0.95)
        _RimPower ("Rim Power", Range(0.5, 6.0)) = 1.8
        _ExpandMeters ("Base Expand (m)", Range(0.0, 0.15)) = 0.006
        _DistanceExpand ("Distance Expand Factor", Range(0.0, 0.01)) = 0.0
        _MaxExpandMeters ("Max Expand (m)", Range(0.0, 0.5)) = 0.25
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent+50"
            "RenderType" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ThroughWallOverlay"
            Tags { "LightMode" = "UniversalForward" }
            ZTest Always
            ZWrite Off
            Cull Back
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _CoreColor;
                half4 _RimColor;
                half _RimPower;
                float _ExpandMeters;
                float _DistanceExpand;
                float _MaxExpandMeters;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionHCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                float3 viewDirWS : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings vert(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float3 worldPos = TransformObjectToWorld(input.positionOS.xyz);
                float3 normalWS = normalize(TransformObjectToWorldNormal(input.normalOS));
                float camDist = length(_WorldSpaceCameraPos - worldPos);
                float expand = min(_ExpandMeters + camDist * _DistanceExpand, _MaxExpandMeters);
                worldPos += normalWS * expand;

                output.positionHCS = TransformWorldToHClip(worldPos);
                output.normalWS = normalWS;
                output.viewDirWS = GetWorldSpaceViewDir(worldPos);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 n = normalize(input.normalWS);
                float3 v = normalize(input.viewDirWS);
                half ndotv = saturate(abs(dot(n, v)));
                half rim = pow(1.0 - ndotv, _RimPower);

                half3 col = lerp(_CoreColor.rgb, _RimColor.rgb, rim);
                half alpha = saturate(lerp(_CoreColor.a, _RimColor.a, rim));
                return half4(col, alpha);
            }
            ENDHLSL
        }
    }
}
