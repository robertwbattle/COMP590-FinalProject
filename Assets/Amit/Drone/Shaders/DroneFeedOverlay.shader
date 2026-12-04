Shader "BlindSpot/DroneFeedOverlay"
{
    Properties
    {
        _TintColor ("Feed Tint", Color) = (0.72, 0.90, 0.86, 1)
        _FeedOpacity ("Feed Opacity", Range(0, 1)) = 1
        _ScanlineStrength ("Scanline Strength", Range(0, 0.5)) = 0.085
        _ScanlineCount ("Scanline Count", Range(40, 480)) = 190
        _GrainStrength ("Grain Strength", Range(0, 0.5)) = 0.065
        _StaticIntensity ("Static Intensity", Range(0, 1)) = 0.06
        _EdgeVignette ("Subtle Lens Edge", Range(0, 0.5)) = 0.14
    }
    SubShader
    {
        Tags
        {
            "Queue" = "Overlay+80"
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
                half4 _TintColor;
                half _FeedOpacity;
                half _ScanlineStrength;
                half _ScanlineCount;
                half _GrainStrength;
                half _StaticIntensity;
                half _EdgeVignette;
            CBUFFER_END

            half Hash12(float2 p)
            {
                float3 p3 = frac(float3(p.xyx) * 0.1031);
                p3 += dot(p3, p3.yzx + 33.33);
                return (half)frac((p3.x + p3.y) * p3.z);
            }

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

                float2 uv = input.uv;
                float t = _Time.y;

                // Subtle CRT / camera scanlines (cheap sine, zero texture lookups)
                half scanWave = 0.5h + 0.5h * (half)sin(uv.y * _ScanlineCount * 6.2831853 + t * 8.0);
                half scanDark = scanWave * _ScanlineStrength;

                // Fine animated sensor grain (pixel-grid quantized so it reads cleanly in VR)
                float2 grainCell = floor(uv * 220.0) + floor(t * 36.0) * float2(17.3, 31.7);
                half grainNoise = Hash12(grainCell);
                half grainAlpha = grainNoise * _GrainStrength;

                // Static snow + rolling interference tear band (scales up on mode switch & MapBounds edge)
                float2 staticCell = floor(float2(uv.x * 140.0, uv.y * 95.0)) + floor(t * 50.0) * float2(29.1, 13.7);
                half staticSnow = Hash12(staticCell);

                half bandCenter = (half)frac(t * 0.85);
                half bandDist = abs((half)uv.y - bandCenter);
                half tearBand = smoothstep(0.08h, 0.0h, bandDist) * _StaticIntensity;
                half staticAmount = saturate(_StaticIntensity * (0.35h + 0.65h * staticSnow) + tearBand * (0.45h + 0.55h * staticSnow));

                // Soft camera-lens edge darkening (leaves center crystal clear for spotting silhouettes)
                float2 centered = (uv - 0.5) * 2.0;
                half edgeMask = smoothstep(0.55h, 1.25h, (half)length(centered)) * _EdgeVignette;

                // Combine dark scanline/edge frame with bright radio static snow
                half3 darkColor = half3(0.03h, 0.07h, 0.06h);
                half3 snowColor = _TintColor.rgb * (0.75h + 0.45h * staticSnow);

                half baseDarkAlpha = saturate(scanDark + edgeMask);
                half brightAlpha = saturate(grainAlpha + staticAmount * 0.62h);
                half totalAlpha = saturate((baseDarkAlpha + brightAlpha) * _FeedOpacity);

                half snowWeight = brightAlpha / max(0.001h, baseDarkAlpha + brightAlpha);
                half3 finalColor = lerp(darkColor, snowColor, snowWeight);

                return half4(finalColor, totalAlpha);
            }
            ENDHLSL
        }
    }
}
