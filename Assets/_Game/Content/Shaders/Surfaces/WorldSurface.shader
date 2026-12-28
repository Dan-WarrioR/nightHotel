Shader "NightHotel/WorldSurface"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.2
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _EmissionMap ("Emission Map", 2D) = "white" {}

        [Header(World Mapping)]
        _TileSize ("Tile Size (m)", Vector) = (1, 1, 0, 0)
        _TileOffset ("Tile Offset (m)", Vector) = (0, 0, 0, 0)

        [Header(Horizontal Faces)]
        _FlatSurfaceColor ("Color", Color) = (0.2, 0.17, 0.24, 1)
        _FlatSurfaceOverride ("Override", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags { "RenderType" = "Opaque" "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" }

        HLSLINCLUDE
        #define _NORMALMAP
        #include "Assets/_Game/Content/Shaders/Common/EffectLitInput.hlsl"
        #include "Assets/_Game/Content/Shaders/Common/EffectWorldMapping.hlsl"

        CBUFFER_START(UnityPerMaterial)
            float4 _BaseMap_ST;
            half4 _BaseColor;
            half _BumpScale;
            half _Smoothness;
            half _Metallic;
            half4 _EmissionColor;
            float4 _TileSize;
            float4 _TileOffset;
            half4 _FlatSurfaceColor;
            half _FlatSurfaceOverride;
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
            WorldMapping mapping = CreateWorldMapping(input.positionWS, input.normalWS, _TileSize.xy, _TileOffset.xy);
            half3 albedo = SAMPLE_TEXTURE2D(_BaseMap, sampler_BaseMap, mapping.uv).rgb * _BaseColor.rgb;
            if (mapping.isHorizontal)
            {
                albedo = lerp(albedo, _FlatSurfaceColor.rgb, _FlatSurfaceOverride);
            }

            half3 normalMap = UnpackNormalScale(SAMPLE_TEXTURE2D(_BumpMap, sampler_BumpMap, mapping.uv), _BumpScale);
            if (mapping.isHorizontal)
            {
                normalMap = normalize(lerp(normalMap, half3(0.0, 0.0, 1.0), _FlatSurfaceOverride));
            }
            half3 normalWS = WorldMappingNormal(mapping, input.normalWS, normalMap);

            surface.albedo = albedo;
            surface.normalTS = EffectWorldNormalToTangent(normalWS, input);
            half3 emissionMap = mapping.isHorizontal ? half3(0.0, 0.0, 0.0) : SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, mapping.uv).rgb;
            surface.emission = emissionMap * _EmissionColor.rgb;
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
