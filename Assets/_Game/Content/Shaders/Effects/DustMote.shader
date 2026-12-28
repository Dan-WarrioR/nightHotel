Shader "NightHotel/DustMote"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (1, 0.9, 0.8, 1)
        _LitBrightness ("Brightness In Light", Float) = 2.2
        _AmbientBrightness ("Brightness In Shadow", Range(0, 1)) = 0.04
        _Softness ("Dot Softness", Range(0.05, 1)) = 0.6
        _CameraFadeDistance ("Camera Fade Distance", Float) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "DustMote"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _LitBrightness;
                half _AmbientBrightness;
                half _Softness;
                float _CameraFadeDistance;
            CBUFFER_END

            static const float MinimumDistance = 0.0001;

            struct Attributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float2 uv : TEXCOORD1;
                half4 color : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.uv = input.uv;
                output.color = input.color;
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            half3 LightAt(float3 positionWS, float2 screenUV)
            {
                half3 light = 0.0;
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = positionWS;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    uint additionalLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(additionalLightCount)
                        Light additionalLight = GetAdditionalLight(lightIndex, positionWS, half4(1.0, 1.0, 1.0, 1.0));
                        light += additionalLight.color * additionalLight.distanceAttenuation;
                    LIGHT_LOOP_END
                #endif
                return light;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float distanceFromCenter = length(input.uv - 0.5) * 2.0;
                half disc = 1.0 - smoothstep(1.0 - _Softness, 1.0, distanceFromCenter);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                half3 light = LightAt(input.positionWS, screenUV) * _LitBrightness + _AmbientBrightness;

                float cameraDistance = distance(input.positionWS, GetCameraPositionWS());
                half nearFade = saturate(cameraDistance / max(_CameraFadeDistance, MinimumDistance));

                half3 color = _BaseColor.rgb * light * disc * nearFade * input.color.rgb * input.color.a;
                color = MixFogColor(color, half3(0.0, 0.0, 0.0), InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor));
                return half4(color, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
