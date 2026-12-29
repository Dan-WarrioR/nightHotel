Shader "NightHotel/Prop"
{
    Properties
    {
        [MainTexture] _BaseMap ("Albedo", 2D) = "white" {}
        [MainColor] _BaseColor ("Tint", Color) = (1, 1, 1, 1)
        _MaskMap ("Mask (R Metallic, A Smoothness)", 2D) = "black" {}
        [Normal] _BumpMap ("Normal Map", 2D) = "bump" {}
        _BumpScale ("Normal Scale", Float) = 1
        _Smoothness ("Smoothness", Range(0, 1)) = 0.35
        _Metallic ("Metallic", Range(0, 1)) = 0
        [HDR] _EmissionColor ("Emission", Color) = (0, 0, 0, 0)
        _EmissionMap ("Emission Map", 2D) = "white" {}
        _WorldTile ("World Tile Size (m, 0 = mesh UV)", Float) = 0
        _WorldTileOffset ("World Tile Offset (m)", Vector) = (0, 0, 0, 0)
        [Enum(UnityEngine.Rendering.CullMode)] _Cull ("Cull", Float) = 2

        [Header(Light Steps)]
        _LightEdge ("Light Edge (start, end)", Vector) = (0.20, 0.24, 0, 0)
        _LightGain ("Light Gain", Float) = 1.5
        _LightSaturation ("Light Saturation", Range(0, 1)) = 0.85
        _BrightestLight ("Brightest Light", Float) = 3.2
        _AmbientStrength ("Ambient Strength", Float) = 1
        _LitFillShare ("Fill Kept In Light", Range(0, 1)) = 0.55
        _ScreenSpaceOcclusion ("Screen Space Occlusion", Range(0, 1)) = 1

        [Header(Shine)]
        _ShineEdge ("Shine Edge (start, end)", Vector) = (0.42, 0.46, 0, 0)
        _Shine ("Shine", Range(0, 1)) = 0.85
        _GlossShine ("Gloss Shine (narrow props)", Range(0, 1)) = 1
        _GlossRange ("Gloss From Mask Alpha (start, end)", Vector) = (0.28, 0.55, 0, 0)
        _GlossStrength ("Gloss Strength", Float) = 0.16
        _Shininess ("Shininess", Float) = 24
        _ShineTint ("Shine Tint (linear)", Vector) = (1.0, 0.80, 0.66, 0)
        _MetalTint ("Metal Tint (linear)", Vector) = (0.62, 0.50, 0.55, 0)
        _MetalTintShare ("Metal Tint Share", Range(0, 1)) = 0.75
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
            float _WorldTile;
            float4 _WorldTileOffset;
            float4 _LightEdge;
            half _LightGain;
            half _LightSaturation;
            half _BrightestLight;
            half _AmbientStrength;
            half _LitFillShare;
            half _ScreenSpaceOcclusion;
            float4 _ShineEdge;
            half _Shine;
            half _GlossShine;
            float4 _GlossRange;
            half _GlossStrength;
            half _Shininess;
            float4 _ShineTint;
            float4 _MetalTint;
            half _MetalTintShare;
        CBUFFER_END

        TEXTURE2D(_MaskMap);
        SAMPLER(sampler_MaskMap);

        float4 _PropShadowFill;
        float _PropLightBelowStep;
        float _PropMainLightStrength;

        void EffectDisplace(inout float3 positionOS, float3 normalOS, float2 uv)
        {
        }

        float EffectClip(EffectFragmentInput input)
        {
            return 1.0;
        }

        void EffectSurface(EffectFragmentInput input, inout SurfaceData surface)
        {
        }
        ENDHLSL

        Pass
        {
            Name "ForwardLit"
            Tags { "LightMode" = "UniversalForward" }
            Cull [_Cull]

            Stencil
            {
                Ref 64
                WriteMask 64
                Comp Always
                Pass Replace
            }

            HLSLPROGRAM
            #pragma vertex EffectVertex
            #pragma fragment PropForwardFragment
            #include_with_pragmas "Assets/_Game/Content/Shaders/Common/EffectLitForward.hlsl"

            static const half MinimumStrength = 0.0001;
            static const half ShineColorShare = 0.45;

            struct PropLight
            {
                half3 diffuse;
                half shine;
            };

            void AddPropLight(inout PropLight total, Light light, half3 normalWS, half3 viewDirectionWS)
            {
                half attenuation = light.distanceAttenuation * light.shadowAttenuation;
                half facing = saturate(dot(normalWS, light.direction));
                total.diffuse += light.color * (facing * attenuation);
                half3 halfDirection = SafeNormalize(light.direction + viewDirectionWS);
                half highlight = pow(saturate(dot(normalWS, halfDirection)), _Shininess) * facing * attenuation;
                total.shine += highlight * max(light.color.r, max(light.color.g, light.color.b));
            }

            half4 PropForwardFragment(EffectVaryings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                EffectFragmentInput fragmentInput = CreateEffectFragmentInput(input);
                float2 uv = _WorldTile > 0.0 ? (input.positionWS.xz + _WorldTileOffset.xy) / _WorldTile : input.uv;
                SurfaceData surface = EffectBaseSurface(uv);
                half3 normalWS = EffectSurfaceNormalWS(input, surface.normalTS);

                InputData inputData = (InputData)0;
                inputData.positionWS = input.positionWS;
                inputData.positionCS = input.positionCS;
                inputData.normalWS = normalWS;
                inputData.viewDirectionWS = fragmentInput.viewDirectionWS;
                #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
                    inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
                #endif
                inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
                inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
                inputData.shadowMask = half4(1.0, 1.0, 1.0, 1.0);

                half4 mask = SAMPLE_TEXTURE2D(_MaskMap, sampler_MaskMap, uv);
                half metal = mask.r;
                half gloss = smoothstep(_GlossRange.x, _GlossRange.y, mask.a) * _GlossStrength * _GlossShine;
                half3 color = lerp(surface.albedo, surface.albedo * _MetalTint.rgb, metal * _MetalTintShare);

                PropLight total = (PropLight)0;
                Light mainLight = GetMainLight(inputData.shadowCoord, inputData.positionWS, inputData.shadowMask);
                mainLight.color *= _PropMainLightStrength;
                AddPropLight(total, mainLight, normalWS, inputData.viewDirectionWS);
                #if defined(_ADDITIONAL_LIGHTS)
                    uint additionalLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(additionalLightCount)
                        Light additionalLight = GetAdditionalLight(lightIndex, inputData.positionWS, inputData.shadowMask);
                        AddPropLight(total, additionalLight, normalWS, inputData.viewDirectionWS);
                    LIGHT_LOOP_END
                #endif

                half strength = max(total.diffuse.r, max(total.diffuse.g, total.diffuse.b));
                half3 hue = total.diffuse / max(strength, MinimumStrength);
                half3 clearLight = lerp(half3(1.0, 1.0, 1.0), hue, _LightSaturation) * min(strength * _LightGain, _BrightestLight);
                half lightBlur = fwidth(strength);
                half lightStep = smoothstep(_LightEdge.x - lightBlur, _LightEdge.y + lightBlur, strength);

                AmbientOcclusionFactor occlusion = GetScreenSpaceAmbientOcclusion(inputData.normalizedScreenSpaceUV);
                half indirectOcclusion = lerp(1.0, occlusion.indirectAmbientOcclusion, _ScreenSpaceOcclusion);
                half directOcclusion = lerp(1.0, occlusion.directAmbientOcclusion, _ScreenSpaceOcclusion);
                half3 ambient = (SampleSH(normalWS) * _AmbientStrength + _PropShadowFill.rgb) * indirectOcclusion;
                half3 fill = ambient * lerp(1.0, _LitFillShare, lightStep);
                half3 lit = color * (fill + clearLight * lerp(_PropLightBelowStep, 1.0, lightStep) * directOcclusion);

                half shineBlur = fwidth(total.shine);
                half shineStep = smoothstep(_ShineEdge.x - shineBlur, _ShineEdge.y + shineBlur, total.shine);
                half shineAmount = shineStep * (metal + gloss) * _Shine;
                lit += shineAmount * lerp(color, _ShineTint.rgb, ShineColorShare);
                lit += SAMPLE_TEXTURE2D(_EmissionMap, sampler_EmissionMap, uv).rgb * _EmissionColor.rgb;
                lit = MixFog(lit, inputData.fogCoord);
                return half4(lit, 1.0);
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
