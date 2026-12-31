Shader "NightHotel/SecurityFeed"
{
    Properties
    {
        [MainTexture] _MainTex ("Feed", 2D) = "black" {}
        _Brightness ("Brightness", Range(0, 6)) = 2.5
        _Contrast ("Contrast", Range(0, 2)) = 1.15
        _BlackLevel ("Black Level", Range(0, 0.3)) = 0.04
        _Fisheye ("Fisheye", Range(0, 0.5)) = 0.12
        _Grain ("Grain", Range(0, 0.5)) = 0.08
        _GrainSize ("Grain Size", Range(1, 4)) = 1.5
        _LineStrength ("Line Strength", Range(0, 1)) = 0.08
        _LineDensity ("Line Density", Float) = 180
        _Vignette ("Vignette", Range(0, 2)) = 0.6
        _Tint ("Tint", Color) = (1, 1, 1, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" }

        Pass
        {
            Name "SecurityFeed"
            ZTest Always
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/ShaderLibrary/Color.hlsl"
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            static const float CornerRadiusSquared = 2.0;
            static const half3 LuminanceWeights = half3(0.299, 0.587, 0.114);

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);

            CBUFFER_START(UnityPerMaterial)
                float4 _MainTex_ST;
                float4 _MainTex_TexelSize;
                half _Brightness;
                half _Contrast;
                half _BlackLevel;
                float _Fisheye;
                half _Grain;
                float _GrainSize;
                half _LineStrength;
                float _LineDensity;
                half _Vignette;
                half4 _Tint;
            CBUFFER_END

            struct Attributes
            {
                float4 positionOS : POSITION;
                float2 uv : TEXCOORD0;
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 uv : TEXCOORD0;
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.uv = input.uv;
                return output;
            }

            float2 BarrelUV(float2 uv)
            {
                float2 centered = uv * 2.0 - 1.0;
                float radiusSquared = dot(centered, centered);
                centered *= (1.0 + _Fisheye * radiusSquared) / (1.0 + _Fisheye * CornerRadiusSquared);
                return centered * 0.5 + 0.5;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float2 uv = BarrelUV(input.uv);
                half3 color = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).rgb;
                half luminance = LinearToSRGB(dot(color, LuminanceWeights));
                luminance = luminance * _Brightness;
                luminance = (luminance - 0.5) * _Contrast + 0.5;

                float2 grainCell = floor(input.uv * _MainTex_TexelSize.zw / _GrainSize);
                half grain = EffectHash21(grainCell + frac(_Time.y * 7.31) * 113.0) - 0.5;
                luminance += grain * _Grain;

                half scanline = 1.0 - _LineStrength * (0.5 + 0.5 * sin(input.uv.y * _LineDensity * TWO_PI));
                luminance *= scanline;

                float2 vignetteUV = input.uv * (1.0 - input.uv.yx);
                half vignette = pow(saturate(vignetteUV.x * vignetteUV.y * 16.0), _Vignette * 0.25);
                luminance = lerp(_BlackLevel, 1.0, saturate(luminance * vignette));

                return half4(SRGBToLinear(luminance * _Tint.rgb), 1.0);
            }
            ENDHLSL
        }
    }
}
