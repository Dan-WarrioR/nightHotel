Shader "NightHotel/SloshingLiquid"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Liquid Color", Color) = (0.13, 0.075, 0.045, 1)
        [HideInInspector] _BumpMap ("Normal Map", 2D) = "bump" {}
        [HideInInspector] _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.9
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)

        [Header(Shape)]
        _Radius ("Surface Radius (Object)", Float) = 0.5
        _HalfHeight ("Half Height (Object)", Float) = 1
        [HideInInspector] _SurfacePlaneOS ("Surface Plane (Object)", Vector) = (0, 1, 0, -1000)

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
            float _HalfHeight;
            float4 _SurfacePlaneOS;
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
        static const float MinimumRayAlignment = 0.0001;
        static const float SurfaceClipTolerance = 0.0001;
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

        float LiquidHeight(float2 normalizedPosition)
        {
            float distanceFromCenter = length(normalizedPosition);
            float rings = sin(distanceFromCenter * _RippleDensity - _Time.y * _RippleSpeed * TwoPi) * 0.5 + 0.5;
            float fine = EffectFractalNoise(normalizedPosition * FineNoiseScale + _Time.y * FineNoiseSpeed);
            return lerp(rings, fine, FineNoiseWeight) * saturate(1.0 - distanceFromCenter);
        }

        float4 SurfacePlaneWS()
        {
            float3 normalWS = TransformObjectToWorldNormal(_SurfacePlaneOS.xyz);
            float3 pointOS = -_SurfacePlaneOS.xyz * _SurfacePlaneOS.w / max(dot(_SurfacePlaneOS.xyz, _SurfacePlaneOS.xyz), MinimumRayAlignment * MinimumRayAlignment);
            return float4(normalWS, -dot(normalWS, TransformObjectToWorld(pointOS)));
        }

        float LiquidEntryFraction(float3 cameraWS, float3 positionWS)
        {
            float3 rayWS = positionWS - cameraWS;
            float3 originOS = TransformWorldToObject(cameraWS);
            float3 rayOS = TransformWorldToObject(positionWS) - originOS;
            float entry = 0.0;

            float sideA = dot(rayOS.xz, rayOS.xz);
            if (sideA > MinimumRayAlignment * MinimumRayAlignment)
            {
                float sideB = 2.0 * dot(originOS.xz, rayOS.xz);
                float sideC = dot(originOS.xz, originOS.xz) - _Radius * _Radius;
                float discriminant = max(sideB * sideB - 4.0 * sideA * sideC, 0.0);
                entry = max(entry, (-sideB - sqrt(discriminant)) / (2.0 * sideA));
            }

            if (abs(rayOS.y) > MinimumRayAlignment)
            {
                float bottomCap = (-_HalfHeight - originOS.y) / rayOS.y;
                float topCap = (_HalfHeight - originOS.y) / rayOS.y;
                entry = max(entry, min(bottomCap, topCap));
            }

            float4 plane = SurfacePlaneWS();
            float cameraHeight = dot(plane.xyz, cameraWS) + plane.w;
            float planeAlignment = dot(plane.xyz, rayWS);
            if (cameraHeight > 0.0 && planeAlignment < -MinimumRayAlignment)
            {
                entry = max(entry, -cameraHeight / planeAlignment);
            }

            return saturate(entry);
        }

        float3 SurfacePointWS(float3 positionWS)
        {
            float3 cameraWS = GetCameraPositionWS();
            return cameraWS + (positionWS - cameraWS) * LiquidEntryFraction(cameraWS, positionWS);
        }

        float LiquidDepth(EffectVaryings input)
        {
            float4 surfaceCS = TransformWorldToHClip(SurfacePointWS(input.positionWS));
            return surfaceCS.z / surfaceCS.w;
        }

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            float4 plane = SurfacePlaneWS();
            return SurfaceClipTolerance - (dot(plane.xyz, input.positionWS) + plane.w);
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
            float3 surfaceOS = TransformWorldToObject(SurfacePointWS(input.positionWS));
            float2 normalizedPosition = surfaceOS.xz / max(_Radius, MinimumRadius);
            float distanceFromCenter = saturate(length(normalizedPosition));

            float2 swirlPosition = Rotate(normalizedPosition, _Time.y * _SwirlSpeed + distanceFromCenter * _SwirlTwist);
            float swirl = EffectFractalNoise(swirlPosition * _SwirlScale);
            float rim = smoothstep(1.0 - _CremaWidth, 1.0, distanceFromCenter);
            float crema = saturate(rim + (swirl - 0.5) * 2.0 * _CremaSwirl * smoothstep(0.2, 0.85, distanceFromCenter));
            surface.albedo = lerp(_BaseColor.rgb, _CremaColor.rgb, crema);
            surface.smoothness = lerp(_Smoothness, _Smoothness * 0.55, crema);

            float heightRight = LiquidHeight(normalizedPosition + float2(GradientStep, 0.0));
            float heightLeft = LiquidHeight(normalizedPosition - float2(GradientStep, 0.0));
            float heightForward = LiquidHeight(normalizedPosition + float2(0.0, GradientStep));
            float heightBack = LiquidHeight(normalizedPosition - float2(0.0, GradientStep));
            float2 slope = float2(heightRight - heightLeft, heightForward - heightBack) / (2.0 * GradientStep) * _RippleStrength;

            float3 axisRightWS = TransformObjectToWorldDir(float3(1.0, 0.0, 0.0));
            float3 axisForwardWS = TransformObjectToWorldDir(float3(0.0, 0.0, 1.0));
            half3 normalWS = normalize(SurfacePlaneWS().xyz - axisRightWS * slope.x - axisForwardWS * slope.y);
            surface.normalTS = EffectWorldNormalToTangent(normalWS, input);
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull Off

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment LiquidForwardFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitForward.hlsl"

            half4 LiquidForwardFragment(EffectVaryings input, out float depth : SV_Depth) : SV_Target
            {
                depth = LiquidDepth(input);
                input.positionWS = SurfacePointWS(input.positionWS);
                return EffectForwardFragment(input);
            }
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }
            ZWrite On
            ZTest LEqual
            ColorMask 0
            Cull Off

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
            Cull Off

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment LiquidDepthFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitDepth.hlsl"

            half LiquidDepthFragment(EffectVaryings input, out float depth : SV_Depth) : SV_Target
            {
                EffectDepthFragment(input);
                depth = LiquidDepth(input);
                return depth;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Off

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment LiquidDepthNormalsFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitDepthNormals.hlsl"

            void LiquidDepthNormalsFragment(
                EffectVaryings input
                , out half4 outNormalWS : SV_Target0
            #ifdef _WRITE_RENDERING_LAYERS
                , out uint outRenderingLayers : SV_Target1
            #endif
                , out float depth : SV_Depth
            )
            {
                EffectDepthNormalsFragment(input, outNormalWS
            #ifdef _WRITE_RENDERING_LAYERS
                    , outRenderingLayers
            #endif
                );
                depth = LiquidDepth(input);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
