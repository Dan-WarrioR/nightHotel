Shader "NightHotel/SpreadingStain"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (0.22, 0.01, 0.02, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Wetness", Range(0, 1)) = 0.85
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)

        [Header(Spread)]
        _Spread ("Spread", Range(0, 1)) = 0.5
        _SpreadNoiseScale ("Noise Scale", Float) = 5
        _SpreadNoiseStrength ("Noise Strength", Range(0, 1)) = 0.55
        _SpreadEdgeSoftness ("Edge Softness", Range(0.001, 0.2)) = 0.03
        _SpreadRimDarkening ("Rim Darkening", Range(0, 1)) = 0.6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        HLSLINCLUDE
        #include "Assets/_Game/Content/Shaders/Common/EffectLitInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            half _Spread;
            float _SpreadNoiseScale;
            half _SpreadNoiseStrength;
            half _SpreadEdgeSoftness;
            half _SpreadRimDarkening;
        CBUFFER_END

        static const float SpreadOvershoot = 0.6;

        float StainCoverage(float2 uv)
        {
            float distanceFromCenter = length(uv - 0.5) * 2.0;
            float noise = EffectFractalNoise(uv * _SpreadNoiseScale) - 0.5;
            float reach = _Spread * (1.0 + SpreadOvershoot);
            return reach - (distanceFromCenter + noise * _SpreadNoiseStrength);
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            if (_Spread <= 0.0)
            {
                return -1.0;
            }

            return StainCoverage(input.uv);
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            float coverage = StainCoverage(input.uv);
            half alpha = saturate(coverage / _SpreadEdgeSoftness);
            half rim = 1.0 - saturate(coverage / (_SpreadEdgeSoftness * 6.0));
            surface.albedo *= 1.0 - rim * _SpreadRimDarkening;
            surface.alpha *= alpha;
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Offset -1, -1
            Cull Back

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment EffectForwardFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitForward.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
