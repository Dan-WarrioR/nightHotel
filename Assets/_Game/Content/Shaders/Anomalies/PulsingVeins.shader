Shader "NightHotel/PulsingVeins"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Vein Color", Color) = (0.18, 0.02, 0.03, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Wetness", Range(0, 1)) = 0.7
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)

        [Header(Veins)]
        _VeinAmount ("Spread", Range(0, 1)) = 0.7
        _VeinScale ("Scale", Float) = 4
        _VeinThickness ("Thickness", Range(0.01, 0.2)) = 0.07
        [HDR] _PulseColor ("Pulse Color", Color) = (2.5, 0.15, 0.1, 1)
        _HeartRate ("Heart Rate", Float) = 1.1
        _PulseTravel ("Pulse Travel Delay", Float) = 1.2
        _ReliefStrength ("Relief Strength", Float) = 5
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
            half _VeinAmount;
            float _VeinScale;
            half _VeinThickness;
            half4 _PulseColor;
            float _HeartRate;
            float _PulseTravel;
            float _ReliefStrength;
        CBUFFER_END

        static const float ReliefStep = 0.002;
        static const float SecondBeatDelay = 0.22;

        float RidgedVein(float2 position, float thickness)
        {
            float2 warp = float2(EffectFractalNoise(position * 0.5 + 3.1), EffectFractalNoise(position * 0.5 + 7.7)) - 0.5;
            float ridge = 1.0 - abs(EffectFractalNoise(position + warp * 1.8) * 2.0 - 1.0);
            return smoothstep(1.0 - thickness, 1.0 - thickness * 0.3, ridge);
        }

        float SpreadMask(float2 uv)
        {
            float distanceFromCenter = length(uv - 0.5) * 2.0;
            float edgeNoise = EffectFractalNoise(uv * 6.0) - 0.5;
            return saturate((_VeinAmount * 1.3 - distanceFromCenter + edgeNoise * 0.4) / 0.15);
        }

        float VeinHeight(float2 uv, float spread)
        {
            float2 position = uv * _VeinScale;
            float trunks = RidgedVein(position, _VeinThickness * 1.6);
            float branches = RidgedVein(position * 2.3 + 11.0, _VeinThickness) * 0.7;
            return max(trunks, branches) * spread;
        }

        float Heartbeat(float time)
        {
            float phase = frac(time * _HeartRate);
            float firstBeat = exp(-pow((phase - 0.1) * 18.0, 2.0));
            float secondBeat = exp(-pow((phase - 0.1 - SecondBeatDelay) * 18.0, 2.0)) * 0.6;
            return firstBeat + secondBeat;
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            return _VeinAmount > 0.0 ? 1.0 : -1.0;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            float spread = SpreadMask(input.uv);
            float height = 0.0;
            [branch]
            if (spread > 0.0)
            {
                height = VeinHeight(input.uv, spread);
            }

            surface.normalTS = HeightToNormalTS(height, input.uv, _ReliefStrength * ReliefStep);
            surface.alpha *= saturate(height * 2.5);

            float distanceFromCenter = length(input.uv - 0.5);
            half pulse = Heartbeat(_Time.y - distanceFromCenter * _PulseTravel);
            surface.emission += _PulseColor.rgb * pulse * height;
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
