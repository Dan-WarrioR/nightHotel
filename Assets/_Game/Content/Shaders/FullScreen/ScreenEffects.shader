Shader "Hidden/NightHotel/ScreenEffects"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "ScreenEffects"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            float4 _GlitchParams;
            float4 _AnalogParams;
            float4 _StaticParams;
            float4 _TunnelParams;
            float4 _TunnelColor;
            float4 _WarpParams;

            #define GLITCH_INTENSITY _GlitchParams.x
            #define GLITCH_BLOCK_SIZE _GlitchParams.y
            #define GLITCH_RATE _GlitchParams.z
            #define GLITCH_COLOR_SPLIT _GlitchParams.w
            #define ANALOG_INTENSITY _AnalogParams.x
            #define ANALOG_TRACKING_SPEED _AnalogParams.y
            #define ANALOG_COLOR_BLEED _AnalogParams.z
            #define ANALOG_NOISE _AnalogParams.w
            #define STATIC_INTENSITY _StaticParams.x
            #define STATIC_SCALE _StaticParams.y
            #define STATIC_FLICKER _StaticParams.z
            #define TUNNEL_INTENSITY _TunnelParams.x
            #define TUNNEL_RADIUS _TunnelParams.y
            #define TUNNEL_PULSE_RATE _TunnelParams.z
            #define TUNNEL_DESATURATION _TunnelParams.w
            #define WARP_INTENSITY _WarpParams.x
            #define WARP_FREQUENCY _WarpParams.y
            #define WARP_SPEED _WarpParams.z

            static const float GlitchBurstThreshold = 0.35;
            static const float GlitchBlockChance = 0.75;

            half3 SampleSource(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, saturate(uv), 0).rgb;
            }

            float GlitchBurst(float time)
            {
                float burstStep = floor(time * GLITCH_RATE * 0.25);
                float burst = step(GlitchBurstThreshold, EffectHash11(burstStep + 0.17));
                return lerp(burst, 1.0, saturate(GLITCH_INTENSITY * 2.0 - 1.0));
            }

            float2 ApplyWarp(float2 uv, float time)
            {
                float2 centered = uv - 0.5;
                float waveX = sin(uv.y * WARP_FREQUENCY + time * WARP_SPEED) + sin(uv.y * WARP_FREQUENCY * 2.3 - time * WARP_SPEED * 0.7) * 0.5;
                float waveY = cos(uv.x * WARP_FREQUENCY * 0.8 + time * WARP_SPEED * 1.1);
                float pulse = 1.0 + sin(time * WARP_SPEED * 0.5) * 0.5;
                float2 offset = float2(waveX, waveY) * 0.006 * WARP_INTENSITY;
                offset += centered * dot(centered, centered) * 0.12 * WARP_INTENSITY * pulse;
                return uv + offset;
            }

            float2 ApplyGlitchBlocks(float2 uv, float time, out float blockMask)
            {
                float glitchStep = floor(time * GLITCH_RATE);
                float2 blockCount = float2(GLITCH_BLOCK_SIZE * 0.6, GLITCH_BLOCK_SIZE);
                float2 block = floor(uv * blockCount);
                float rowRandom = EffectHash21(float2(block.y, glitchStep));
                float blockRandom = EffectHash21(block + glitchStep * 3.7);
                float burst = GlitchBurst(time);

                float shiftedRow = step(1.0 - GLITCH_INTENSITY * 0.5 * burst, rowRandom);
                blockMask = step(1.0 - GLITCH_INTENSITY * (1.0 - GlitchBlockChance) * burst, blockRandom);

                float rowShift = (EffectHash21(float2(block.y, glitchStep + 5.0)) - 0.5) * 0.15 * GLITCH_INTENSITY;
                float2 blockShift = (EffectHash22(block + glitchStep) - 0.5) * 0.08 * GLITCH_INTENSITY;
                return uv + float2(rowShift * shiftedRow, 0.0) + blockShift * blockMask;
            }

            float2 ApplyAnalogJitter(float2 uv, float time, out float trackingBand)
            {
                float bandPosition = frac(time * ANALOG_TRACKING_SPEED * 0.1);
                float bandDistance = abs(uv.y - (1.0 - bandPosition));
                trackingBand = (1.0 - smoothstep(0.0, 0.06, bandDistance)) * ANALOG_INTENSITY;

                float lineNoise = EffectHash21(float2(floor(uv.y * 480.0), floor(time * 24.0))) - 0.5;
                float wobble = sin(uv.y * 30.0 + time * 3.0) * 0.0015;
                float jitter = (lineNoise * 0.002 + wobble) * ANALOG_INTENSITY + trackingBand * lineNoise * 0.05;
                return uv + float2(jitter, 0.0);
            }

            half3 SampleSplit(float2 uv, float2 splitOffset)
            {
                half red = SampleSource(uv + splitOffset).r;
                half green = SampleSource(uv).g;
                half blue = SampleSource(uv - splitOffset).b;
                return half3(red, green, blue);
            }

            half3 ApplyAnalogColor(half3 color, float2 uv, float time, float trackingBand)
            {
                half3 bleed = SampleSource(uv + float2(ANALOG_COLOR_BLEED * 0.004, 0.0));
                color = lerp(color, half3(color.r, lerp(color.g, bleed.g, 0.5), bleed.b), ANALOG_INTENSITY);

                half luminance = Luminance(color);
                half3 tapeTone = lerp(half3(luminance, luminance, luminance), color, 0.75) * half3(1.02, 0.98, 1.05);
                color = lerp(color, tapeTone, ANALOG_INTENSITY);

                half scanline = 0.92 + 0.08 * sin(uv.y * _ScaledScreenParams.y * PI * 0.5);
                half grain = (EffectHash21(uv * _ScaledScreenParams.xy + frac(time * 43.0) * 113.0) - 0.5) * ANALOG_NOISE;
                color = color * lerp(1.0, scanline, ANALOG_INTENSITY) + grain * ANALOG_INTENSITY;
                color += trackingBand * (EffectHash21(float2(uv.x * 600.0, floor(time * 30.0))) * 0.35);
                return color;
            }

            half3 ApplyTunnel(half3 color, float2 uv, float time)
            {
                float aspect = _ScaledScreenParams.x / _ScaledScreenParams.y;
                float2 centered = (uv - 0.5) * float2(aspect, 1.0);
                float heartbeat = pow(saturate(sin(time * TUNNEL_PULSE_RATE * TWO_PI) * 0.5 + 0.5), 6.0);
                float radius = TUNNEL_RADIUS * (1.0 - heartbeat * 0.12 * TUNNEL_INTENSITY);
                float edge = smoothstep(radius, radius + 0.55, length(centered)) * TUNNEL_INTENSITY;

                half luminance = Luminance(color);
                half3 desaturated = lerp(color, half3(luminance, luminance, luminance), TUNNEL_DESATURATION * TUNNEL_INTENSITY);
                return lerp(desaturated, _TunnelColor.rgb * luminance, edge * 0.6) * (1.0 - edge * 0.85);
            }

            half3 ApplyStatic(half3 color, float2 uv, float time)
            {
                float2 pixel = floor(uv * _ScaledScreenParams.xy / max(STATIC_SCALE, 1.0));
                half noise = EffectHash21(pixel + frac(time * 61.0) * 251.0);
                half rollingBar = 0.85 + 0.15 * sin(uv.y * 8.0 - time * 14.0);
                half flicker = 1.0 - STATIC_FLICKER * EffectHash11(floor(time * 30.0));
                half3 staticColor = noise * rollingBar * flicker;
                return lerp(color, staticColor, STATIC_INTENSITY);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float time = _Time.y;
                float2 uv = input.texcoord;

                if (WARP_INTENSITY > 0.0)
                {
                    uv = ApplyWarp(uv, time);
                }

                float blockMask = 0.0;
                if (GLITCH_INTENSITY > 0.0)
                {
                    uv = ApplyGlitchBlocks(uv, time, blockMask);
                }

                float trackingBand = 0.0;
                if (ANALOG_INTENSITY > 0.0)
                {
                    uv = ApplyAnalogJitter(uv, time, trackingBand);
                }

                float splitAmount = GLITCH_COLOR_SPLIT * GLITCH_INTENSITY * GlitchBurst(time) * (0.4 + blockMask) + ANALOG_COLOR_BLEED * ANALOG_INTENSITY * 0.0015;
                half3 color = splitAmount > 0.0 ? SampleSplit(uv, float2(splitAmount, 0.0)) : SampleSource(uv);

                if (GLITCH_INTENSITY > 0.0)
                {
                    half3 inverted = 1.0 - color;
                    color = lerp(color, inverted, blockMask * step(0.92, EffectHash21(input.texcoord.yy * 13.0 + floor(time * GLITCH_RATE))));
                }

                if (ANALOG_INTENSITY > 0.0)
                {
                    color = ApplyAnalogColor(color, uv, time, trackingBand);
                }

                if (TUNNEL_INTENSITY > 0.0)
                {
                    color = ApplyTunnel(color, input.texcoord, time);
                }

                if (STATIC_INTENSITY > 0.0)
                {
                    color = ApplyStatic(color, input.texcoord, time);
                }

                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }
}
