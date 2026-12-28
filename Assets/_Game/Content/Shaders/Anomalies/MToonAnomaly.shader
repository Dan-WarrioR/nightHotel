Shader "NightHotel/MToonAnomaly"
{
    Properties
    {
        _AlphaMode ("alphaMode", Int) = 0
        _TransparentWithZWrite ("mtoon.transparentWithZWrite", Int) = 0
        _Cutoff ("alphaCutoff", Range(0, 1)) = 0.5
        _RenderQueueOffset ("mtoon.renderQueueOffsetNumber", Int) = 0
        _DoubleSided ("doubleSided", Int) = 0

        _Color ("pbrMetallicRoughness.baseColorFactor", Color) = (1, 1, 1, 1)
        _MainTex ("pbrMetallicRoughness.baseColorTexture", 2D) = "white" {}
        _ShadeColor ("mtoon.shadeColorFactor", Color) = (1, 1, 1, 1)
        _ShadeTex ("mtoon.shadeMultiplyTexture", 2D) = "white" {}
        [Normal] _BumpMap ("normalTexture", 2D) = "bump" {}
        _BumpScale ("normalTexture.scale", Float) = 1.0
        _ShadingShiftFactor ("mtoon.shadingShiftFactor", Range(-1, 1)) = -0.05
        _ShadingShiftTex ("mtoon.shadingShiftTexture", 2D) = "black" {}
        _ShadingShiftTexScale ("mtoon.shadingShiftTexture.scale", Float) = 1
        _ShadingToonyFactor ("mtoon.shadingToonyFactor", Range(0, 1)) = 0.95

        _GiEqualization ("mtoon.giEqualizationFactor", Range(0, 1)) = 0.9

        [HDR] _EmissionColor ("emissiveFactor", Color) = (0, 0, 0, 1)
        _EmissionMap ("emissiveTexture", 2D) = "white" {}

        _MatcapColor ("mtoon.matcapFactor", Color) = (0, 0, 0, 1)
        _MatcapTex ("mtoon.matcapTexture", 2D) = "black" {}
        _RimColor ("mtoon.parametricRimColorFactor", Color) = (0, 0, 0, 1)
        _RimFresnelPower ("mtoon.parametricRimFresnelPowerFactor", Range(0, 100)) = 5.0
        _RimLift ("mtoon.parametricRimLiftFactor", Range(0, 1)) = 0
        _RimTex ("mtoon.rimMultiplyTexture", 2D) = "white" {}
        _RimLightingMix ("mtoon.rimLightingMixFactor", Range(0, 1)) = 1

        _OutlineWidthMode ("mtoon.outlineWidthMode", Int) = 0
        [PowerSlider(2.2)] _OutlineWidth ("mtoon.outlineWidthFactor", Range(0, 0.05)) = 0
        _OutlineWidthTex ("mtoon.outlineWidthMultiplyTexture", 2D) = "white" {}
        _OutlineColor ("mtoon.outlineColorFactor", Color) = (0, 0, 0, 1)
        _OutlineLightingMix ("mtoon.outlineLightingMixFactor", Range(0, 1)) = 1

        _UvAnimMaskTex ("mtoon.uvAnimationMaskTexture", 2D) = "white" {}
        _UvAnimScrollXSpeed ("mtoon.uvAnimationScrollXSpeedFactor", Float) = 0
        _UvAnimScrollYSpeed ("mtoon.uvAnimationScrollYSpeedFactor", Float) = 0
        _UvAnimRotationSpeed ("mtoon.uvAnimationRotationSpeedFactor", Float) = 0

        _M_CullMode ("_CullMode", Float) = 2.0
        _M_SrcBlend ("_SrcBlend", Float) = 1.0
        _M_DstBlend ("_DstBlend", Float) = 0.0
        _M_ZWrite ("_ZWrite", Float) = 1.0
        _M_AlphaToMask ("_AlphaToMask", Float) = 0.0
        _M_DebugMode ("_DebugMode", Float) = 0.0
        _M_EditMode ("_EditMode", Float) = 0.0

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

        [Header(Possessed Eyes)]
        _EyePossession ("Amount", Range(0, 1)) = 0
        [Enum(None, 0, Sclera, 1, Iris, 2, Highlight, 3)] _EyePart ("Eye Part", Float) = 0
        [HDR] _PossessedIrisColor ("Iris Color", Color) = (6, 0.25, 0.1, 1)
        _PossessedScleraColor ("Sclera Color", Color) = (0.01, 0.01, 0.01, 1)

        [Header(Spectral)]
        _SpectralAmount ("Amount", Range(0, 1)) = 0
        _SpectralOpacity ("Opacity", Range(0, 1)) = 0.4
        _SpectralFlicker ("Flicker", Range(0, 1)) = 0.25
        _SpectralTint ("Tint", Color) = (0.55, 0.7, 0.85, 1)
        [HDR] _SpectralRimColor ("Rim Color", Color) = (0.4, 0.9, 1.4, 1)

        [Header(Face Twitch)]
        _TwitchStrength ("Strength", Range(0, 1)) = 0
        _TwitchPivot ("Pivot (World)", Vector) = (0, 1.4, 0, 0)
        _TwitchNeckHeight ("Neck Height (World)", Float) = 1.35
        _TwitchRate ("Rate", Float) = 18
        _TwitchAngle ("Max Angle", Float) = 18
        _TwitchOffset ("Max Offset", Float) = 0.025

        [Header(Faceless)]
        _FacelessAmount ("Amount", Range(0, 1)) = 0
        [Enum(None, 0, Feature, 1, Hidden, 2)] _FacePart ("Face Part", Float) = 0
        _FacelessSkinColor ("Skin Color", Color) = (1, 0.9, 0.85, 1)
        _FacelessNoiseScale ("Smear Scale", Float) = 18

        [Header(Distorted Face)]
        _FaceDistortAmount ("Amount", Range(0, 1)) = 0
        _FaceDistortHeadPosition ("Head Position (World)", Vector) = (0, 1.45, 0, 0)
        _FaceDistortForward ("Head Forward (World)", Vector) = (0, 0, 1, 0)
        _FaceDistortRadius ("Radius", Float) = 0.12
        _FaceDistortTwist ("Max Twist (Degrees)", Float) = 110
        _FaceDistortDrag ("Lower Face Drag", Float) = 0.035
        _FaceDistortUpOffset ("Up Offset", Float) = 0.05
        _FaceDistortForwardOffset ("Front Fade Depth", Float) = 0.04
        _FaceDistortWobbleSpeed ("Wobble Speed", Float) = 1.3

        [Header(Shadow Person)]
        _ShadowAmount ("Amount", Range(0, 1)) = 0
        _ShadowColor ("Color", Color) = (0.005, 0.005, 0.008, 1)
        [HDR] _ShadowEyeColor ("Eye Color", Color) = (4, 3.6, 3, 1)
        _ShadowEdgeNoiseScale ("Edge Noise Scale", Float) = 9
        _ShadowEdgeSpeed ("Edge Rise Speed", Float) = 1.2
        _ShadowEdgeWidth ("Edge Width", Range(0, 1)) = 0.55
    }

    SubShader
    {
        Tags
        {
            "RenderType" = "Opaque"
            "RenderPipeline" = "UniversalPipeline"
            "UniversalMaterialType" = "Lit"
            "IgnoreProjector" = "True"
        }

        Pass
        {
            Name "UniversalForward"
            Tags { "LightMode" = "UniversalForward" }

            Cull [_M_CullMode]
            Blend [_M_SrcBlend] [_M_DstBlend]
            ZWrite [_M_ZWrite]
            ZTest LEqual
            BlendOp Add, Max
            AlphaToMask [_M_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile __ _ALPHATEST_ON _ALPHABLEND_ON
            #pragma multi_compile __ _NORMALMAP
            #pragma multi_compile __ _MTOON_EMISSIVEMAP
            #pragma multi_compile __ _MTOON_RIMMAP
            #pragma multi_compile __ _MTOON_PARAMETERMAP
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS
            #pragma multi_compile _ _MAIN_LIGHT_SHADOWS_CASCADE
            #pragma multi_compile _ _ADDITIONAL_LIGHTS_VERTEX _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _FORWARD_PLUS
            #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
            #pragma multi_compile_fragment _ _SHADOWS_SOFT
            #pragma multi_compile _ LIGHTMAP_SHADOW_MIXING
            #pragma multi_compile _ SHADOWS_SHADOWMASK
            #pragma multi_compile_fragment _ _SCREEN_SPACE_OCCLUSION

            #pragma vertex AnomalyMToonVertex
            #pragma fragment AnomalyMToonFragment

            #define MTOON_URP
            #define MTOON_ANOMALY_FORWARD

            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_forward_vertex.hlsl"
            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_forward_fragment.hlsl"
            #include "Assets/_Game/Content/Shaders/Anomalies/MToonAnomaly.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "MToonOutline"
            Tags { "LightMode" = "MToonOutline" }

            Cull Front
            Blend [_M_SrcBlend] [_M_DstBlend]
            ZWrite [_M_ZWrite]
            ZTest LEqual
            Offset 1, 1
            BlendOp Add, Max
            AlphaToMask [_M_AlphaToMask]

            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile __ _ALPHATEST_ON _ALPHABLEND_ON
            #pragma multi_compile __ _NORMALMAP
            #pragma multi_compile __ _MTOON_EMISSIVEMAP
            #pragma multi_compile __ _MTOON_RIMMAP
            #pragma multi_compile __ _MTOON_PARAMETERMAP
            #pragma multi_compile __ _MTOON_OUTLINE_WORLD _MTOON_OUTLINE_SCREEN

            #pragma vertex AnomalyMToonVertex
            #pragma fragment AnomalyMToonFragment

            #define MTOON_URP
            #define MTOON_PASS_OUTLINE
            #define MTOON_ANOMALY_FORWARD

            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_forward_vertex.hlsl"
            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_forward_fragment.hlsl"
            #include "Assets/_Game/Content/Shaders/Anomalies/MToonAnomaly.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }

            Cull [_M_CullMode]
            ZWrite On
            ColorMask 0

            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile __ _ALPHATEST_ON _ALPHABLEND_ON

            #pragma vertex AnomalyMToonVertex
            #pragma fragment AnomalyMToonFragment

            #define MTOON_URP
            #define MTOON_ANOMALY_DEPTH_ONLY

            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_depthonly_vertex.hlsl"
            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_depthonly_fragment.hlsl"
            #include "Assets/_Game/Content/Shaders/Anomalies/MToonAnomaly.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }

            Cull [_M_CullMode]
            ZWrite On

            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile __ _ALPHATEST_ON _ALPHABLEND_ON
            #pragma multi_compile __ _NORMALMAP

            #pragma vertex AnomalyMToonVertex
            #pragma fragment AnomalyMToonFragment

            #define MTOON_URP
            #define MTOON_ANOMALY_DEPTH_NORMALS

            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_depthnormals_vertex.hlsl"
            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_depthnormals_fragment.hlsl"
            #include "Assets/_Game/Content/Shaders/Anomalies/MToonAnomaly.hlsl"
            ENDHLSL
        }

        Pass
        {
            Name "ShadowCaster"
            Tags { "LightMode" = "ShadowCaster" }

            Cull [_M_CullMode]
            ZWrite On
            ZTest LEqual

            HLSLPROGRAM
            #pragma target 3.0
            #pragma multi_compile_instancing
            #pragma multi_compile __ _ALPHATEST_ON _ALPHABLEND_ON

            #pragma vertex AnomalyMToonVertex
            #pragma fragment AnomalyMToonFragment

            #define MTOON_URP
            #define MTOON_ANOMALY_SHADOW_CASTER

            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_shadowcaster_vertex.hlsl"
            #include "Packages/com.vrmc.vrm/MToon10/Shaders/vrmc_materials_mtoon_shadowcaster_fragment.hlsl"
            #include "Assets/_Game/Content/Shaders/Anomalies/MToonAnomaly.hlsl"
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
