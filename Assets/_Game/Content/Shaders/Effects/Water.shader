Shader "NightHotel/Water"
{
    Properties
    {
        _ShallowColor ("Shallow Color", Color) = (0.78, 0.9, 0.96, 1)
        _DeepColor ("Deep Color", Color) = (0.32, 0.55, 0.72, 1)
        _Depth ("Depth Tint", Range(0, 1)) = 0.6
        _Refraction ("Refraction", Range(0, 0.1)) = 0.025
        _WobbleScale ("Wobble Per Meter", Float) = 18
        _WobbleSpeed ("Wobble Speed", Float) = 0.25
        _Smoothness ("Smoothness", Range(0, 1)) = 0.95
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.45
        _ShineEdge ("Shine Edge (start, end)", Vector) = (0.42, 0.46, 0, 0)
        _Shininess ("Shininess", Float) = 90
        _ShineStrength ("Shine Strength", Float) = 1.2
        _RimColor ("Rim Color", Color) = (0.85, 0.95, 1, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-10" }

        Pass
        {
            Name "Water"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BLENDING
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_BOX_PROJECTION
            #pragma multi_compile_fragment _ _REFLECTION_PROBE_ATLAS
            #pragma multi_compile _ _ADDITIONAL_LIGHTS
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _ShallowColor;
                half4 _DeepColor;
                half _Depth;
                float _Refraction;
                float _WobbleScale;
                float _WobbleSpeed;
                half _Smoothness;
                half _ReflectionStrength;
                float4 _ShineEdge;
                half _Shininess;
                half _ShineStrength;
                half4 _RimColor;
                half _RimStrength;
            CBUFFER_END

            static const float WobbleStep = 0.37;
            static const half RimPower = 3.0;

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
                half3 normalWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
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
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            float2 Wobble(float3 positionWS, float time)
            {
                float3 place = positionWS * _WobbleScale + float3(0.0, time, 0.0);
                float across = EffectValueNoise(place.xy + place.z) - 0.5;
                float along = EffectValueNoise(place.zy + WobbleStep - place.x) - 0.5;
                return float2(across, along);
            }

            half Shine(half3 normalWS, half3 viewDirectionWS, Light light)
            {
                half3 halfDirection = SafeNormalize(light.direction + viewDirectionWS);
                half highlight = pow(saturate(dot(normalWS, halfDirection)), _Shininess) * light.distanceAttenuation * light.shadowAttenuation;
                half brightness = max(light.color.r, max(light.color.g, light.color.b));
                return smoothstep(_ShineEdge.x, _ShineEdge.y, highlight * brightness);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float time = _Time.y * _WobbleSpeed;
                float2 wobble = Wobble(input.positionWS, time);
                half3 normalWS = normalize(input.normalWS);
                half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half facing = saturate(dot(normalWS, viewDirectionWS));

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 refractedUV = screenUV + wobble * _Refraction * facing;
                half3 behind = SampleSceneColor(refractedUV);
                half3 tint = lerp(_ShallowColor.rgb, _DeepColor.rgb, facing * _Depth);
                half3 color = behind * tint;

                half fresnel = pow(1.0 - facing, RimPower);
                half3 reflectVector = reflect(-viewDirectionWS, normalWS);
                half3 reflection = GlossyEnvironmentReflection(reflectVector, input.positionWS, 1.0 - _Smoothness, 1.0, screenUV);
                color += reflection * lerp(0.04, 1.0, fresnel) * _ReflectionStrength;
                color += _RimColor.rgb * fresnel * _RimStrength * SampleSH(normalWS);

                half3 shine = 0.0;
                Light mainLight = GetMainLight();
                shine += mainLight.color * Shine(normalWS, viewDirectionWS, mainLight);
                #if defined(_ADDITIONAL_LIGHTS)
                    InputData inputData = (InputData)0;
                    inputData.positionWS = input.positionWS;
                    inputData.normalizedScreenSpaceUV = screenUV;
                    uint additionalLightCount = GetAdditionalLightsCount();
                    LIGHT_LOOP_BEGIN(additionalLightCount)
                        Light additionalLight = GetAdditionalLight(lightIndex, input.positionWS, half4(1.0, 1.0, 1.0, 1.0));
                        shine += additionalLight.color * Shine(normalWS, viewDirectionWS, additionalLight);
                    LIGHT_LOOP_END
                #endif
                color += shine * _ShineStrength;

                color = MixFog(color, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
