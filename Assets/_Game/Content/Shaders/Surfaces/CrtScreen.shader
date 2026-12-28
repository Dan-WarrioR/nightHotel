Shader "NightHotel/CrtScreen"
{
    Properties
    {
        [MainTexture] _BaseMap ("Screen", 2D) = "black" {}
        [HDR] _ScreenTint ("Tint", Color) = (1.4, 1.4, 1.4, 1)
        _PowerOn ("Power", Range(0, 1)) = 1
        _Curvature ("Curvature", Range(0, 0.4)) = 0.12
        _ScanlineDensity ("Scanline Density", Float) = 360
        _ScanlineStrength ("Scanline Strength", Range(0, 1)) = 0.35
        _ChromaticOffset ("Chromatic Offset", Range(0, 0.01)) = 0.0015
        _Flicker ("Flicker", Range(0, 0.3)) = 0.04
        _NoiseStrength ("Noise", Range(0, 0.5)) = 0.05
        _VignetteStrength ("Vignette", Range(0, 2)) = 0.8
        _Interference ("Interference", Range(0, 1)) = 0
        _OffColor ("Off Color", Color) = (0.015, 0.018, 0.02, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
        #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

        TEXTURE2D(_BaseMap);
        SAMPLER(sampler_BaseMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _ScreenTint;
            half _PowerOn;
            float _Curvature;
            float _ScanlineDensity;
            half _ScanlineStrength;
            float _ChromaticOffset;
            half _Flicker;
            half _NoiseStrength;
            half _VignetteStrength;
            half _Interference;
            half4 _OffColor;
        CBUFFER_END

        struct Attributes
        {
            float4 positionOS : POSITION;
            float3 normalOS : NORMAL;
            float2 uv : TEXCOORD0;
            UNITY_VERTEX_INPUT_INSTANCE_ID
        };

        struct Varyings
        {
            float4 positionCS : SV_POSITION;
            float2 uv : TEXCOORD0;
            half3 normalWS : TEXCOORD1;
            half fogFactor : TEXCOORD2;
            UNITY_VERTEX_INPUT_INSTANCE_ID
            UNITY_VERTEX_OUTPUT_STEREO
        };

        Varyings Vertex(Attributes input)
        {
            Varyings output = (Varyings)0;
            UNITY_SETUP_INSTANCE_ID(input);
            UNITY_TRANSFER_INSTANCE_ID(input, output);
            UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
            VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
            output.positionCS = positionInputs.positionCS;
            output.uv = TRANSFORM_TEX(input.uv, _BaseMap);
            output.normalWS = TransformObjectToWorldNormal(input.normalOS);
            output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
            return output;
        }
        ENDHLSL

        Pass
        {
            Name "CrtScreen"
            Tags { "LightMode" = "UniversalForward" }

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            static const float PowerLineHeight = 0.004;

            float2 CurveUV(float2 uv)
            {
                float2 centered = uv * 2.0 - 1.0;
                centered *= 1.0 + dot(centered.yx, centered.yx) * _Curvature;
                return centered * 0.5 + 0.5;
            }

            half3 SampleScreen(float2 uv)
            {
                half red = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv + float2(_ChromaticOffset, 0.0)).r;
                half green = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv).g;
                half blue = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, uv - float2(_ChromaticOffset, 0.0)).b;
                return half3(red, green, blue);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float time = _Time.y;
                float2 uv = CurveUV(input.uv);
                half insideScreen = step(0.0, uv.x) * step(uv.x, 1.0) * step(0.0, uv.y) * step(uv.y, 1.0);

                float verticalSquash = saturate(_PowerOn * 2.0 - 1.0);
                float horizontalSquash = saturate(_PowerOn * 2.0);
                float2 powerUV = (uv - 0.5) / max(float2(lerp(0.02, 1.0, horizontalSquash), lerp(PowerLineHeight, 1.0, verticalSquash)), 0.0001) + 0.5;
                half powerMask = step(0.0, powerUV.x) * step(powerUV.x, 1.0) * step(0.0, powerUV.y) * step(powerUV.y, 1.0) * step(0.001, _PowerOn);

                float rollingBand = frac(time * 0.23);
                float bandDistance = abs(uv.y - rollingBand);
                float bandMask = (1.0 - smoothstep(0.0, 0.08, bandDistance)) * _Interference;
                float lineJitter = (EffectHash21(float2(floor(uv.y * 240.0), floor(time * 30.0))) - 0.5) * 0.04 * _Interference;
                float2 sampleUV = powerUV + float2(lineJitter + bandMask * 0.03, 0.0);

                half3 screen = SampleScreen(sampleUV);
                half scanline = 1.0 - _ScanlineStrength * (0.5 + 0.5 * sin(uv.y * _ScanlineDensity * PI));
                half flicker = 1.0 - _Flicker * EffectHash11(floor(time * 60.0));
                half noise = (EffectHash21(uv * 731.0 + frac(time) * 97.0) - 0.5) * (_NoiseStrength + _Interference * 0.4);
                float2 vignetteUV = uv * (1.0 - uv.yx);
                half vignette = pow(saturate(vignetteUV.x * vignetteUV.y * 16.0), _VignetteStrength * 0.25);

                half3 color = (screen * scanline * flicker + noise + bandMask * 0.25) * vignette * _ScreenTint.rgb;
                half powerFlash = (1.0 - verticalSquash) * step(0.001, _PowerOn) * 2.0;
                color = lerp(color, half3(1.0, 1.0, 1.0) * powerFlash, (1.0 - verticalSquash * horizontalSquash) * powerMask);
                color = lerp(_OffColor.rgb, color, powerMask * insideScreen);
                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            half DepthFragment(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                half3 normalWS = NormalizeNormalPerPixel(input.normalWS);
                #if defined(_GBUFFER_NORMALS_OCT)
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    return half4(PackFloat2To888(saturate(octNormalWS * 0.5 + 0.5)), 0.0);
                #else
                    return half4(normalWS, 0.0);
                #endif
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
