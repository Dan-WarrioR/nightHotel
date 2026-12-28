Shader "NightHotel/LightCone"
{
    Properties
    {
        [HDR] _Color ("Color", Color) = (1, 0.72, 0.48, 1)
        _Intensity ("Intensity", Range(0, 2)) = 0.12
        _TopRadius ("Top Radius (m)", Float) = 0.2
        _BottomRadius ("Bottom Radius (m)", Float) = 1
        _EdgeSoftness ("Edge Softness", Range(0.5, 8)) = 2.5
        _HeightFalloff ("Height Falloff", Range(0.2, 4)) = 1.4
        _SoftDepth ("Soft Contact (m)", Float) = 0.6
        _CameraFade ("Camera Fade (start, end m)", Vector) = (0.4, 1.6, 0, 0)
        _HazeScale ("Haze Per Meter", Float) = 1.6
        _HazeSpeed ("Haze Drift Speed", Float) = 0.06
        _HazeStrength ("Haze Strength", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" }

        Pass
        {
            Name "LightCone"
            Tags { "LightMode" = "UniversalForward" }
            Blend One One
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Color;
                half _Intensity;
                float _TopRadius;
                float _BottomRadius;
                half _EdgeSoftness;
                half _HeightFalloff;
                float _SoftDepth;
                float4 _CameraFade;
                float _HazeScale;
                float _HazeSpeed;
                half _HazeStrength;
            CBUFFER_END

            static const float MeshRadius = 0.5;
            static const float CapNormal = 0.5;
            static const float MinimumDistance = 0.0001;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float height : TEXCOORD2;
                float isSide : TEXCOORD3;
                half fogFactor : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output = (Varyings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_TRANSFER_INSTANCE_ID(input, output);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                float height = saturate(input.positionOS.y * 0.5 + 0.5);
                float radius = lerp(_BottomRadius, _TopRadius, height) / MeshRadius;
                float3 positionOS = float3(input.positionOS.x * radius, input.positionOS.y, input.positionOS.z * radius);
                float3 radialOS = float3(input.positionOS.x, 0.0, input.positionOS.z);
                float radialLength = length(radialOS);
                float3 normalOS = radialLength > MinimumDistance ? radialOS / radialLength : float3(0.0, 1.0, 0.0);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(positionOS);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.normalWS = TransformObjectToWorldNormal(normalOS);
                output.height = height;
                output.isSide = abs(input.normalOS.y) < CapNormal ? 1.0 : 0.0;
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float3 viewDirectionWS = normalize(GetCameraPositionWS() - input.positionWS);
                half facing = abs(dot(normalize(input.normalWS), viewDirectionWS));
                half body = pow(facing, _EdgeSoftness);
                half fall = pow(saturate(input.height), _HeightFalloff);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float fragmentDepth = LinearEyeDepth(input.positionCS.z, _ZBufferParams);
                half contact = saturate((sceneDepth - fragmentDepth) / max(_SoftDepth, MinimumDistance));
                half nearFade = saturate((fragmentDepth - _CameraFade.x) / max(_CameraFade.y - _CameraFade.x, MinimumDistance));

                float2 hazePlace = input.positionWS.xz * _HazeScale + float2(input.positionWS.y * _HazeScale, _Time.y * _HazeSpeed);
                half haze = lerp(1.0, EffectFractalNoise(hazePlace), _HazeStrength);

                half amount = body * fall * contact * nearFade * haze * input.isSide * _Intensity;
                half3 color = _Color.rgb * amount;
                color = MixFogColor(color, half3(0.0, 0.0, 0.0), InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor));
                return half4(color, 0.0);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
