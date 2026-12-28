Shader "Hidden/NightHotel/EdgeOutline"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend One SrcAlpha

        Pass
        {
            Name "EdgeOutline"

            Stencil
            {
                Ref 64
                ReadMask 64
                Comp Equal
            }

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            float4 _EdgeOutlineColor;
            float4 _EdgeOutlineParams;
            float4 _EdgeOutlineSurface;
            float4 _EdgeOutlineFade;

            #define OUTLINE_INTENSITY _EdgeOutlineParams.x
            #define OUTLINE_THICKNESS _EdgeOutlineParams.y
            #define OUTLINE_THRESHOLD _EdgeOutlineParams.z
            #define SURFACE_SHARE _EdgeOutlineSurface.x
            #define SURFACE_SHADE _EdgeOutlineSurface.y

            static const float MinimumInverseDepth = 0.000001;

            float InverseDepth(float2 uv)
            {
                return 1.0 / LinearEyeDepth(SampleSceneDepth(uv), _ZBufferParams);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                float2 offset = _CameraDepthTexture_TexelSize.xy * OUTLINE_THICKNESS;
                float center = InverseDepth(uv);
                float left = InverseDepth(uv - float2(offset.x, 0.0));
                float right = InverseDepth(uv + float2(offset.x, 0.0));
                float down = InverseDepth(uv - float2(0.0, offset.y));
                float up = InverseDepth(uv + float2(0.0, offset.y));

                float curvature = (abs(left + right - 2.0 * center) + abs(down + up - 2.0 * center)) / max(center, MinimumInverseDepth);
                float farthestNeighbour = min(min(left, right), min(down, up));
                float isNearSide = step(farthestNeighbour, center * (1.0 - OUTLINE_THRESHOLD * 0.5));
                float edge = smoothstep(OUTLINE_THRESHOLD, OUTLINE_THRESHOLD * 2.0, curvature) * isNearSide;

                float eyeDepth = 1.0 / max(center, MinimumInverseDepth);
                float fade = 1.0 - smoothstep(_EdgeOutlineFade.x, _EdgeOutlineFade.y, eyeDepth);
                half amount = saturate(edge * fade * OUTLINE_INTENSITY);
                half3 added = _EdgeOutlineColor.rgb * amount * (1.0 - SURFACE_SHARE);
                half kept = 1.0 - amount + amount * SURFACE_SHARE * SURFACE_SHADE;
                return half4(added, kept);
            }
            ENDHLSL
        }
    }
}
