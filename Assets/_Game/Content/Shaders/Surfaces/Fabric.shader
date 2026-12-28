Shader "NightHotel/Fabric"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.05
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)

        [Header(Pile)]
        _PileDensity ("Fibres Per Meter", Float) = 260
        _NapStretch ("Nap Stretch", Range(1, 8)) = 3
        _PileStrength ("Relief Strength", Range(0, 1)) = 0.35
        _PileShade ("Crevice Shade", Range(0, 0.6)) = 0.25
        _MottleScale ("Mottle Per Meter", Float) = 5
        _MottleStrength ("Mottle Strength", Range(0, 0.5)) = 0.12

        [Header(Sheen)]
        _SheenColor ("Color", Color) = (0.55, 0.4, 0.45, 1)
        _SheenPower ("Falloff", Range(1, 8)) = 3
        _SheenStrength ("Strength", Range(0, 1)) = 0.35

        [Header(Edge)]
        _EdgeWidth ("Fuzz Width (Object Units)", Float) = 0.015
        _EdgeExtents ("Half Extents XZ (Object Units)", Vector) = (1, 1, 0, 0)
        _EdgeSides ("Fuzzy Sides -X +X -Z +Z (0 or 1)", Vector) = (1, 1, 1, 1)
        _EdgeFuzzScale ("Fuzz Noise Per Meter", Float) = 150
    }

    SubShader
    {
        Tags { "RenderType" = "TransparentCutout" "RenderPipeline" = "UniversalPipeline" "Queue" = "AlphaTest" }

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
            float _PileDensity;
            half _NapStretch;
            half _PileStrength;
            half _PileShade;
            float _MottleScale;
            half _MottleStrength;
            half4 _SheenColor;
            half _SheenPower;
            half _SheenStrength;
            float _EdgeWidth;
            float4 _EdgeExtents;
            float4 _EdgeSides;
            float _EdgeFuzzScale;
        CBUFFER_END

        static const float GradientStep = 0.35;
        static const float2 WorldTile = float2(1.0, 1.0);
        static const float2 NoTileOffset = float2(0.0, 0.0);
        static const float MinimumFuzz = 0.00001;
        static const float NoEdge = 1000000.0;
        static const float DetailFadeStart = 0.5;
        static const float DetailFadeEnd = 1.5;

        float PileHeight(float2 positionMeters)
        {
            float2 fibreSpace = positionMeters * _PileDensity;
            float tufts = EffectValueNoise(fibreSpace);
            float nap = EffectValueNoise(float2(fibreSpace.x * 0.5, fibreSpace.y / _NapStretch) + 13.7);
            return lerp(tufts, nap, 0.5);
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            if (_EdgeWidth <= 0.0 || max(max(_EdgeSides.x, _EdgeSides.y), max(_EdgeSides.z, _EdgeSides.w)) <= 0.0)
            {
                return 1.0;
            }

            float2 fromEdge = (_EdgeExtents.xy - abs(input.positionOS.xz)) / max(_EdgeWidth, MinimumFuzz);
            float2 fuzzySide = input.positionOS.xz < 0.0 ? _EdgeSides.xz : _EdgeSides.yw;
            float edgeX = fuzzySide.x > 0.0 ? fromEdge.x : NoEdge;
            float edgeZ = fuzzySide.y > 0.0 ? fromEdge.y : NoEdge;
            float edge = min(edgeX, edgeZ);
            float fuzzNoise = EffectValueNoise(input.positionWS.xz * _EdgeFuzzScale);
            return edge - fuzzNoise;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            WorldMapping mapping = CreateWorldMapping(input.positionWS, input.normalWS, WorldTile, NoTileOffset);
            float stepMeters = GradientStep / max(_PileDensity, 1.0);
            float height = PileHeight(mapping.uv);
            float heightU = PileHeight(mapping.uv + float2(stepMeters, 0.0));
            float heightV = PileHeight(mapping.uv + float2(0.0, stepMeters));
            float fibreFootprint = (fwidth(mapping.uv.x) + fwidth(mapping.uv.y)) * 0.5 * _PileDensity;
            half detail = 1.0 - smoothstep(DetailFadeStart, DetailFadeEnd, fibreFootprint);
            float2 slope = float2(heightU - height, heightV - height) / GradientStep * _PileStrength * detail;
            half3 normalWS = WorldMappingNormal(mapping, input.normalWS, normalize(half3(-slope.x, -slope.y, 1.0)));

            half viewFacing = saturate(dot(normalWS, input.viewDirectionWS));
            half sheen = pow(1.0 - viewFacing, _SheenPower) * _SheenStrength;
            half mottle = 1.0 + (EffectFractalNoise(mapping.uv * _MottleScale) - 0.5) * 2.0 * _MottleStrength;
            surface.albedo *= mottle * lerp(1.0, lerp(1.0 - _PileShade, 1.0, height), detail);
            surface.albedo += _SheenColor.rgb * sheen;
            surface.normalTS = EffectWorldNormalToTangent(normalWS, input);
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
