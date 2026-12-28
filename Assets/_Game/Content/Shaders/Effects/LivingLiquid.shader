Shader "NightHotel/LivingLiquid"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Liquid Color", Color) = (0.03, 0.02, 0.025, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Wetness", Range(0, 1)) = 0.95
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)

        [Header(Flow)]
        _FlowAmount ("Amount", Range(0, 1)) = 0.6
        _FlowSpeed ("Flow Speed", Float) = 1
        _StreakDensity ("Streaks Across", Float) = 14
        _TopCoating ("Top Coating", Range(0, 0.4)) = 0.12
        _ReliefStrength ("Relief Strength", Float) = 6
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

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
            half _FlowAmount;
            float _FlowSpeed;
            float _StreakDensity;
            half _TopCoating;
            float _ReliefStrength;
        CBUFFER_END

        static const float ReliefStep = 0.002;
        static const float StreakLengthOvershoot = 0.25;

        float LiquidHeight(float2 uv)
        {
            float fromTop = 1.0 - uv.y;
            float columnCoordinate = uv.x * _StreakDensity;
            float column = floor(columnCoordinate);
            float local = frac(columnCoordinate) - 0.5;
            float columnRandom = EffectHash21(float2(column, 1.7));

            float streakLength = _FlowAmount * lerp(0.25, 1.0 + StreakLengthOvershoot, columnRandom);
            float progress = saturate(fromTop / max(streakLength, 0.0001));
            float halfWidth = lerp(0.12, 0.34, EffectHash21(float2(column, 5.3))) * lerp(1.0, 0.45, progress);
            float streak = smoothstep(halfWidth, halfWidth * 0.4, abs(local)) * step(fromTop, streakLength);

            float bulbDistance = length(float2(local, (fromTop - streakLength) * _StreakDensity * 0.6));
            float bulb = smoothstep(halfWidth * 1.6, halfWidth * 0.8, bulbDistance) * step(0.05, _FlowAmount);

            float travel = frac(_Time.y * _FlowSpeed * lerp(0.08, 0.2, columnRandom) + columnRandom * 7.0) * streakLength;
            float runnerDistance = length(float2(local, (fromTop - travel) * _StreakDensity * 0.5));
            float runner = smoothstep(halfWidth * 1.3, halfWidth * 0.5, runnerDistance) * step(fromTop, streakLength);

            float coatingEdge = _TopCoating * _FlowAmount * (0.7 + 0.6 * EffectValueNoise(float2(uv.x * 9.0, 0.5)));
            float coating = smoothstep(coatingEdge, coatingEdge - 0.03, fromTop);

            float ripple = 0.75 + 0.25 * sin(fromTop * 60.0 - _Time.y * _FlowSpeed * 6.0 + columnRandom * 20.0);
            return saturate(max(max(streak * ripple, bulb), max(runner, coating)));
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            return _FlowAmount > 0.0 ? 1.0 : -1.0;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            float height = LiquidHeight(input.uv);
            surface.normalTS = HeightToNormalTS(height, input.uv, _ReliefStrength * ReliefStep);
            surface.alpha *= saturate(height * 3.0);
            surface.smoothness = _Smoothness;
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
