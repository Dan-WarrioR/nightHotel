Shader "NightHotel/Breathing"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Breathing)]
        _BreathStrength ("Strength", Range(0, 1)) = 1
        [Enum(Vertex Normal, 0, Fixed Direction, 1, Radial From Y Axis, 2)] _BreathMode ("Swell Direction", Float) = 1
        _BreathDirection ("Fixed Direction (Object)", Vector) = (0, 0, 1, 0)
        _BreathAmplitude ("Amplitude", Float) = 0.04
        _BreathSpeed ("Speed", Float) = 1.2
        _BreathNoiseScale ("Noise Scale", Float) = 1.5
        _BreathIrregularity ("Irregularity", Range(0, 1)) = 0.6
        _BreathFlushColor ("Swell Tint", Color) = (0.55, 0.3, 0.3, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Assets/_Game/Content/Shaders/Common/EffectLitInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            half _BreathStrength;
            float _BreathMode;
            float4 _BreathDirection;
            float _BreathAmplitude;
            float _BreathSpeed;
            float _BreathNoiseScale;
            half _BreathIrregularity;
            half4 _BreathFlushColor;
        CBUFFER_END

        float BreathSwell(float3 positionOS)
        {
            float noise = EffectValueNoise(positionOS.xy * _BreathNoiseScale + positionOS.z * 1.7);
            float phase = _Time.y * _BreathSpeed + noise * TWO_PI * _BreathIrregularity;
            float wave = sin(phase) * 0.5 + 0.5;
            return wave * wave * lerp(1.0, noise, _BreathIrregularity * 0.5);
        }

        static const float BreathModeFixedDirection = 0.5;
        static const float BreathModeRadial = 1.5;

        float3 BreathSwellDirection(float3 positionOS, float3 normalOS)
        {
            if (_BreathMode > BreathModeRadial)
            {
                float3 radial = float3(positionOS.x, 0.0, positionOS.z);
                return dot(radial, radial) > 0.000001 ? normalize(radial) : float3(0.0, 0.0, 0.0);
            }

            if (_BreathMode > BreathModeFixedDirection)
            {
                return normalize(_BreathDirection.xyz + float3(0.0, 0.0, 0.000001));
            }

            return normalOS;
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
            if (_BreathStrength <= 0.0)
            {
                return;
            }

            float3 direction = BreathSwellDirection(positionOS, normalOS);
            positionOS += direction * BreathSwell(positionOS) * _BreathAmplitude * _BreathStrength;
        }

        float EffectClip(EffectFragmentInput input)
        {
            return 1.0;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            half swell = BreathSwell(input.positionOS) * _BreathStrength;
            surface.albedo *= lerp(half3(1.0, 1.0, 1.0), _BreathFlushColor.rgb * 1.6, swell * 0.35);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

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
            Cull [_Cull]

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
            Cull [_Cull]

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
            Cull [_Cull]

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment EffectDepthNormalsFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitDepthNormals.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
