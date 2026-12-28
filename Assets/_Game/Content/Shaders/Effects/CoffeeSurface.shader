Shader "NightHotel/CoffeeSurface"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Coffee Color", Color) = (0.13, 0.075, 0.045, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.9
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)

        [Header(Shape)]
        _Radius ("Surface Radius (Object)", Float) = 0.0388

        [Header(Crema)]
        _CremaColor ("Color", Color) = (0.42, 0.27, 0.15, 1)
        _CremaWidth ("Rim Width", Range(0, 1)) = 0.3
        _CremaSwirl ("Swirl Amount", Range(0, 1)) = 0.45
        _SwirlScale ("Swirl Scale", Float) = 2.2
        _SwirlTwist ("Swirl Twist", Float) = 2.5
        _SwirlSpeed ("Swirl Speed", Float) = 0.08

        [Header(Ripples)]
        _RippleDensity ("Density", Float) = 16
        _RippleSpeed ("Speed", Float) = 0.35
        _RippleStrength ("Strength", Range(0, 0.2)) = 0.04
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #define _NORMALMAP
        #include "Assets/_Game/Content/Shaders/Common/EffectLitInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            float _Radius;
            half4 _CremaColor;
            half _CremaWidth;
            half _CremaSwirl;
            float _SwirlScale;
            float _SwirlTwist;
            float _SwirlSpeed;
            float _RippleDensity;
            float _RippleSpeed;
            float _RippleStrength;
        CBUFFER_END

        static const float MinimumRadius = 0.0001;
        static const float TwoPi = 6.28318530718;
        static const float FineNoiseScale = 9.0;
        static const float FineNoiseSpeed = 0.2;
        static const float FineNoiseWeight = 0.35;
        static const float GradientStep = 0.01;

        float2 Rotate(float2 value, float angle)
        {
            float sine;
            float cosine;
            sincos(angle, sine, cosine);
            return float2(value.x * cosine - value.y * sine, value.x * sine + value.y * cosine);
        }

        float CoffeeHeight(float2 normalizedPosition)
        {
            float distanceFromCenter = length(normalizedPosition);
            float rings = sin(distanceFromCenter * _RippleDensity - _Time.y * _RippleSpeed * TwoPi) * 0.5 + 0.5;
            float fine = EffectFractalNoise(normalizedPosition * FineNoiseScale + _Time.y * FineNoiseSpeed);
            return lerp(rings, fine, FineNoiseWeight) * saturate(1.0 - distanceFromCenter);
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            return 1.0;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            float2 normalizedPosition = input.positionOS.xz / max(_Radius, MinimumRadius);
            float distanceFromCenter = saturate(length(normalizedPosition));

            float2 swirlPosition = Rotate(normalizedPosition, _Time.y * _SwirlSpeed + distanceFromCenter * _SwirlTwist);
            float swirl = EffectFractalNoise(swirlPosition * _SwirlScale);
            float rim = smoothstep(1.0 - _CremaWidth, 1.0, distanceFromCenter);
            float crema = saturate(rim + (swirl - 0.5) * 2.0 * _CremaSwirl * smoothstep(0.2, 0.85, distanceFromCenter));
            surface.albedo = lerp(_BaseColor.rgb, _CremaColor.rgb, crema);
            surface.smoothness = lerp(_Smoothness, _Smoothness * 0.55, crema);

            float heightRight = CoffeeHeight(normalizedPosition + float2(GradientStep, 0.0));
            float heightLeft = CoffeeHeight(normalizedPosition - float2(GradientStep, 0.0));
            float heightForward = CoffeeHeight(normalizedPosition + float2(0.0, GradientStep));
            float heightBack = CoffeeHeight(normalizedPosition - float2(0.0, GradientStep));
            float2 slope = float2(heightRight - heightLeft, heightForward - heightBack) / (2.0 * GradientStep) * _RippleStrength;
            half3 normalOS = normalize(half3(-slope.x, 1.0, -slope.y));
            surface.normalTS = EffectWorldNormalToTangent(TransformObjectToWorldNormal(normalOS), input);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment EffectForwardFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitForward.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Back

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment EffectShadowFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitShadow.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment EffectDepthFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitDepth.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment EffectDepthNormalsFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitDepthNormals.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
