Shader "NightHotel/InteractionOutline"
{
    Properties
    {
        _OutlineColor ("Color", Color) = (1, 1, 1, 1)
        _OutlineThickness ("Thickness", Float) = 2
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _OutlineColor;
            float _OutlineThickness;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Mask"
            Cull Back

            HLSLPROGRAM
            #pragma vertex MaskVertex
            #pragma fragment MaskFragment
            #pragma multi_compile_instancing
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"

            static const float DepthBias = 0.02;

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
            };

            Varyings MaskVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half MaskFragment(Varyings input) : SV_Target
            {
                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneEyeDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragmentEyeDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                clip(sceneEyeDepth + DepthBias - fragmentEyeDepth);
                return 1;
            }
            ENDHLSL
        }

        Pass
        {
            Name "Composite"
            Cull Off
            Blend SrcAlpha OneMinusSrcAlpha

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment CompositeFragment

            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"

            half SampleMask(float2 uv)
            {
                return SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_PointClamp, uv, 0).r;
            }

            half4 CompositeFragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                clip(0.5h - SampleMask(uv));

                float2 texelSize = 1.0 / _ScaledScreenParams.xy;
                int radius = (int)_OutlineThickness;
                int radiusSquared = radius * radius;
                half outline = 0;

                [loop]
                for (int offsetX = -radius; offsetX <= radius; offsetX++)
                {
                    [loop]
                    for (int offsetY = -radius; offsetY <= radius; offsetY++)
                    {
                        if (offsetX * offsetX + offsetY * offsetY <= radiusSquared)
                        {
                            outline = max(outline, SampleMask(uv + float2(offsetX, offsetY) * texelSize));
                        }
                    }
                }

                clip(outline - 0.5h);
                return _OutlineColor;
            }
            ENDHLSL
        }
    }
}
