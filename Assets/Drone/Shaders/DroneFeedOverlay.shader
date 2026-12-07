Shader "BlindSpot/DroneFeedOverlay"
{
    Properties
    {
        _TintColor ("Feed Tint", Color) = (0.68, 0.86, 0.82, 1)
        _FeedOpacity ("Feed Opacity", Range(0, 1)) = 1
        _ScanlineStrength ("Scanline Strength", Range(0, 0.5)) = 0.055
        _ScanlineCount ("Scanline Count", Range(40, 480)) = 240
        _GrainStrength ("Grain Strength", Range(0, 0.5)) = 0.05
        _StaticIntensity ("Static Intensity", Range(0, 1)) = 0.02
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

                // Subtle CRT / camera scanlines (darkening only so dusk lighting is preserved)
                half scanWave = 0.5h + 0.5h * (half)sin(uv.y * _ScanlineCount * 6.2831853 + t * 8.0);
                half scanDark = scanWave * _ScanlineStrength;

                // Fine animated sensor grain (~0.4 deg at 0.78 m / 0.25 m): mostly darkens so dusk shadows stay rich
                float2 grainCell = floor(uv * 420.0) + floor(t * 36.0) * float2(17.3, 31.7);
                half grainNoise = Hash12(grainCell);
                half grainDark = grainNoise * _GrainStrength;
                half grainBright = smoothstep(0.88h, 1.0h, grainNoise) * _GrainStrength * 0.18h;

                // Fine static snow + rolling interference tear band (strong on switch & MapBounds edge bursts)
                float2 staticCell = floor(float2(uv.x * 320.0, uv.y * 220.0)) + floor(t * 50.0) * float2(29.1, 13.7);
                half staticSnow = Hash12(staticCell);

                half burstFactor = saturate((_StaticIntensity - 0.035h) / 0.45h);
                half bandCenter = (half)frac(t * 0.85);
                half bandDist = abs((half)uv.y - bandCenter);
                half tearBand = smoothstep(0.06h, 0.0h, bandDist) * burstFactor;

                // Steady-state static adds only sparse subtle flecks; bursts ramp full snow + tear band
                half steadyStaticDark = smoothstep(0.90h, 1.0h, staticSnow) * _StaticIntensity * 0.55h;
                half steadyStaticBright = smoothstep(0.96h, 1.0h, staticSnow) * _StaticIntensity * 0.25h;
                half burstStaticAmount = saturate(burstFactor * _StaticIntensity * (0.45h + 0.55h * staticSnow)
                    + tearBand * (0.40h + 0.60h * staticSnow));

                // Soft camera-lens edge darkening (visible around outer frame, center stays crystal clear)
                float2 centered = (uv - 0.5) * 2.0;
                half edgeMask = smoothstep(0.45h, 0.95h, (half)length(centered)) * _EdgeVignette;

                // Dark elements use near-black so blending never lifts dark dusk shadows
                half3 darkColor = half3(0.005h, 0.012h, 0.012h);
                half3 subtleCoolColor = _TintColor.rgb * 0.22h;
                half3 burstSnowColor = _TintColor.rgb * (0.72h + 0.45h * staticSnow);

                half darkAlpha = saturate(scanDark + grainDark + steadyStaticDark + edgeMask);
                half subtleBrightAlpha = saturate(grainBright + steadyStaticBright);
                half burstBrightAlpha = saturate(burstStaticAmount * 0.72h);

                half totalAlpha = saturate((darkAlpha + subtleBrightAlpha + burstBrightAlpha) * _FeedOpacity);
                half weightSum = max(0.0001h, darkAlpha + subtleBrightAlpha + burstBrightAlpha);
                half3 finalColor = (darkColor * darkAlpha + subtleCoolColor * subtleBrightAlpha + burstSnowColor * burstBrightAlpha) / weightSum;

                return half4(finalColor, totalAlpha);
            }
            ENDHLSL
        }
    }
}
