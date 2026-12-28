Shader "NightHotel/PeripheralSwap"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo (Looked At)", 2D) = "white" {}
        [MainColor] _BaseColor ("Color", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.3
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Peripheral Swap)]
        _SwapStrength ("Strength", Range(0, 1)) = 1
        [Toggle] _PeripheralOnly ("Only In Peripheral Vision", Float) = 1
        _HiddenMap ("Albedo (Peripheral)", 2D) = "black" {}
        _HiddenColor ("Peripheral Color", Color) = (1, 1, 1, 1)
        [HDR] _HiddenEmission ("Peripheral Emission", Color) = (0, 0, 0, 0)
        _RevealAngle ("Reveal Angle", Range(5, 80)) = 28
        _RevealSoftness ("Reveal Softness", Range(1, 30)) = 8
        _RevealNoiseScale ("Edge Noise Scale", Float) = 8
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #include "Assets/_Game/Content/Shaders/Common/EffectLitInput.hlsl"

        TEXTURE2D(_HiddenMap);
        SAMPLER(sampler_HiddenMap);

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            half _SwapStrength;
            half _PeripheralOnly;
            float4 _HiddenMap_ST;
            half4 _HiddenColor;
            half4 _HiddenEmission;
            float _RevealAngle;
            float _RevealSoftness;
            float _RevealNoiseScale;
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
            if (_SwapStrength <= 0.0)
            {
                return;
            }

            half hidden = _SwapStrength;
            if (_PeripheralOnly > 0.0)
            {
                float3 cameraForwardWS = -UNITY_MATRIX_V[2].xyz;
                float3 toObjectWS = normalize(GetObjectOriginWS() - GetCameraPositionWS());
                float angle = degrees(acos(clamp(dot(cameraForwardWS, toObjectWS), -1.0, 1.0)));
                float edgeNoise = (EffectFractalNoise(input.uv * _RevealNoiseScale) - 0.5) * _RevealSoftness;
                hidden *= smoothstep(_RevealAngle, _RevealAngle + _RevealSoftness, angle + edgeNoise);
            }

            float2 hiddenUV = input.uv * _HiddenMap_ST.xy + _HiddenMap_ST.zw;
            half3 hiddenAlbedo = SAMPLE_TEXTURE2D(_HiddenMap, sampler_HiddenMap, hiddenUV).rgb * _HiddenColor.rgb;
            surface.albedo = lerp(surface.albedo, hiddenAlbedo, hidden);
            surface.emission += _HiddenEmission.rgb * hidden;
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
