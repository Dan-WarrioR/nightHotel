Shader "NightHotel/Glint"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.6
        _Metallic ("Metallic", Range(0, 1)) = 0.8
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Glint)]
        _GlintStrength ("Strength", Range(0, 1)) = 1
        [HDR] _GlintColor ("Color", Color) = (3, 2.8, 2.4, 1)
        _GlintDirection ("Sweep Direction (Object)", Vector) = (1, 1, 0, 0)
        _GlintSpan ("Object Span", Float) = 0.2
        _GlintWidth ("Band Width", Range(0.01, 1)) = 0.18
        _GlintInterval ("Interval", Float) = 3
        _GlintDuration ("Sweep Duration", Float) = 0.6
        _GlintRimPower ("Rim Power", Range(0, 8)) = 1.5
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
            half _GlintStrength;
            half4 _GlintColor;
            float4 _GlintDirection;
            float _GlintSpan;
            float _GlintWidth;
            float _GlintInterval;
            float _GlintDuration;
            half _GlintRimPower;
        CBUFFER_END

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            return 1.0;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            if (_GlintStrength <= 0.0)
            {
                return;
            }

            float interval = max(_GlintInterval, _GlintDuration + 0.001);
            float phase = fmod(_Time.y, interval) / max(_GlintDuration, 0.001);
            if (phase > 1.0)
            {
                return;
            }

            float3 sweepDirection = normalize(_GlintDirection.xyz + float3(0.0, 0.0, 0.0001));
            float coordinate = dot(input.positionOS, sweepDirection) / max(_GlintSpan, 0.0001);
            float bandCenter = lerp(-1.0 - _GlintWidth, 1.0 + _GlintWidth, phase);
            half band = 1.0 - smoothstep(0.0, _GlintWidth, abs(coordinate - bandCenter));
            half rim = pow(1.0 - saturate(dot(input.normalWS, input.viewDirectionWS)), _GlintRimPower);
            surface.emission += _GlintColor.rgb * band * lerp(0.4, 1.0, rim) * _GlintStrength;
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
