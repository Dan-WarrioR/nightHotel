Shader "NightHotel/Anomaly"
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
        [Toggle(_ALPHATEST_ON)] _AlphaClip ("Alpha Clip", Float) = 0
        _Cutoff ("Alpha Cutoff", Range(0, 1)) = 0.5
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Dissolve)]
        _DissolveAmount ("Amount", Range(0, 1)) = 0
        _DissolveNoiseScale ("Noise Scale", Float) = 6
        _DissolveHeightBlend ("Height Blend", Range(0, 1)) = 0.5
        _DissolveHeightMin ("Height Min", Float) = 0
        _DissolveHeightMax ("Height Max", Float) = 2
        _DissolveEdgeWidth ("Edge Width", Range(0, 0.3)) = 0.06
        [HDR] _DissolveEdgeColor ("Edge Color", Color) = (4, 0.6, 0.2, 1)

        [Header(Glitch)]
        _GlitchStrength ("Strength", Range(0, 1)) = 0
        _GlitchRate ("Rate", Float) = 14
        _GlitchSliceDensity ("Slice Density", Float) = 18
        _GlitchOffset ("Offset", Float) = 0.12
        [HDR] _GlitchColor ("Color", Color) = (0.2, 1.6, 2, 1)
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

        HLSLINCLUDE
        #include "Assets/_Game/Content/Shaders/Common/EffectLitInput.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            half _Cutoff;
            half _DissolveAmount;
            float _DissolveNoiseScale;
            half _DissolveHeightBlend;
            float _DissolveHeightMin;
            float _DissolveHeightMax;
            half _DissolveEdgeWidth;
            half4 _DissolveEdgeColor;
            half _GlitchStrength;
            float _GlitchRate;
            float _GlitchSliceDensity;
            float _GlitchOffset;
            half4 _GlitchColor;
        CBUFFER_END

        #include "Assets/_Game/Content/Shaders/Anomalies/AnomalyEffect.hlsl"

        float3 FragmentNormalOS(EffectFragmentInput input)
        {
            return normalize(TransformWorldToObjectDir(input.normalWS));
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
            AnomalyDisplace(positionOS);
        }

        float EffectClip(EffectFragmentInput input)
        {
            float clipValue = AnomalyClipValue(input.positionOS, FragmentNormalOS(input), input.positionWS);
            #if defined(_ALPHATEST_ON)
                clipValue = min(clipValue, SampleAlbedoAlpha(input.uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)).a * _BaseColor.a - _Cutoff);
            #endif
            return clipValue;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            half edge = AnomalyDissolveEdge(input.positionOS, FragmentNormalOS(input), input.positionWS);
            surface.emission += _DissolveEdgeColor.rgb * edge;
            surface.albedo *= 1.0 - edge;

            if (_GlitchStrength > 0.0)
            {
                half3 tint;
                half band = AnomalyGlitchBand(input.positionOS, tint);
                surface.emission += tint * band;
                surface.albedo *= AnomalyGlitchScanline(input.positionCS);
            }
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
            #pragma shader_feature_local _ALPHATEST_ON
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
            #pragma shader_feature_local _ALPHATEST_ON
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
            #pragma shader_feature_local _ALPHATEST_ON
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
            #pragma shader_feature_local _ALPHATEST_ON
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitDepthNormals.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
