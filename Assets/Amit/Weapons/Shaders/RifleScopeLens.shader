Shader "BlindSpot/RifleScopeLens"
{
    Properties
    {
        _MainTex ("Scope RenderTexture", 2D) = "black" {}
        _Active ("Scope Active", Range(0, 1)) = 0
        _ReticleColor ("Reticle Color", Color) = (0.04, 0.04, 0.04, 0.95)
        _CenterDotColor ("Center Dot Color", Color) = (0.95, 0.16, 0.12, 0.95)
        _IdleGlassColor ("Idle Glass Color", Color) = (0.03, 0.05, 0.06, 1)
        _RimColor ("Rim Color", Color) = (0.02, 0.02, 0.02, 1)
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Geometry+10"
            "RenderType" = "Opaque"
            "IgnoreProjector" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

        Pass
        {
            Name "ScopeLens"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                half _Active;
                half4 _ReticleColor;
                half4 _CenterDotColor;
                half4 _IdleGlassColor;
                half4 _RimColor;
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
                output.uv = TRANSFORM_TEX(input.uv, _MainTex);
                return output;
            }

            half4 frag(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 centered = input.uv - float2(0.5, 0.5);
                float dist = length(centered);

                // Circular eyepiece silhouette
                clip(0.495 - dist);

                half3 viewColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, input.uv).rgb;

                // Subtle reflection gradient when camera is idle (rifle released)
                half idleHighlight = saturate(0.25 - length(centered - float2(-0.14, 0.14))) * 0.25;
                half3 idleColor = _IdleGlassColor.rgb + idleHighlight;

                half3 color = lerp(idleColor, viewColor, saturate(_Active));

                // Optical edge vignette inside the circular aperture
                half vignette = 1.0 - smoothstep(0.36, 0.48, dist) * 0.45;
                color *= vignette;

                // Crisp sniper crosshair centered at exact UV (0.5, 0.5)
                float ax = abs(centered.x);
                float ay = abs(centered.y);
                float aa = max(fwidth(dist), 0.0012);

                // Fine inner crosshairs
                float fineH = 1.0 - smoothstep(0.0016 - aa, 0.0016 + aa, ay);
                float fineV = 1.0 - smoothstep(0.0016 - aa, 0.0016 + aa, ax);
                float fineCross = max(fineH, fineV);

                // Outer duplex thicker posts (from r = 0.24 outward)
                float outerMask = smoothstep(0.235, 0.245, dist);
                float thickH = (1.0 - smoothstep(0.0065 - aa, 0.0065 + aa, ay)) * outerMask;
                float thickV = (1.0 - smoothstep(0.0065 - aa, 0.0065 + aa, ax)) * outerMask;
                float duplex = max(thickH, thickV);

                // Mil-dot range stadia ticks at 0.08, 0.16
                float tickDistX = min(abs(ax - 0.08), abs(ax - 0.16));
                float tickDistY = min(abs(ay - 0.08), abs(ay - 0.16));
                float hTicks = (1.0 - smoothstep(0.0018 - aa, 0.0018 + aa, tickDistX)) * (1.0 - smoothstep(0.011, 0.013, ay));
                float vTicks = (1.0 - smoothstep(0.0018 - aa, 0.0018 + aa, tickDistY)) * (1.0 - smoothstep(0.011, 0.013, ax));
                float ticks = max(hTicks, vTicks);

                float reticleAlpha = saturate(max(max(fineCross, duplex), ticks)) * _ReticleColor.a;
                color = lerp(color, _ReticleColor.rgb, reticleAlpha * lerp(0.35, 1.0, saturate(_Active)));

                // Illuminated center aim dot at exact (0.5, 0.5)
                float centerDot = (1.0 - smoothstep(0.0045 - aa, 0.0045 + aa, dist)) * _CenterDotColor.a * saturate(_Active);
                color = lerp(color, _CenterDotColor.rgb, centerDot);

                // Dark circular eyepiece rim
                float rimMask = smoothstep(0.465, 0.482, dist);
                color = lerp(color, _RimColor.rgb, rimMask);

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
