Shader "NightHotel/Puddle"
{
    Properties
    {
        [Header(Shape)]
        _PuddleScale ("Puddle Noise Per Meter", Float) = 0.45
        _Coverage ("Coverage", Range(0, 1)) = 0.35
        _EdgeSoftness ("Edge Softness", Range(0.001, 0.3)) = 0.06
        _Seed ("Seed", Float) = 0

        [Header(Water)]
        _WaterColor ("Water Color", Color) = (0.02, 0.018, 0.03, 1)
        _ReflectionTint ("Reflection Tint", Color) = (0.85, 0.85, 0.92, 1)
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.9
        _FacingReflection ("Reflection Facing Camera", Range(0, 1)) = 0.35
        _Smoothness ("Smoothness (fallback)", Range(0, 1)) = 0.95

        [Header(Trace)]
        _TraceDistance ("Trace Distance (m)", Float) = 40
        _TraceThickness ("Hit Thickness (m)", Float) = 1.5

        [Header(Ripples)]
        _RippleDensity ("Ripples Per Meter", Float) = 3
        _RippleSpeed ("Ripple Speed", Float) = 1.3
        _RippleStrength ("Ripple Strength", Range(0, 1)) = 0.25
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent-20" }

        Pass
        {
            Name "Puddle"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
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
            #pragma multi_compile _ _CLUSTER_LIGHT_LOOP

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                float _PuddleScale;
                half _Coverage;
                half _EdgeSoftness;
                float _Seed;
                half4 _WaterColor;
                half4 _ReflectionTint;
                half _ReflectionStrength;
                half _FacingReflection;
                half _Smoothness;
                float _TraceDistance;
                float _TraceThickness;
                float _RippleDensity;
                float _RippleSpeed;
                half _RippleStrength;
            CBUFFER_END

            static const int TraceStepCount = 24;
            static const int RefineStepCount = 4;
            static const float RippleRingWidth = 0.12;
            static const float RippleMaxRadius = 0.9;
            static const float ScreenEdgeFade = 12.0;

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

            half PuddleMask(float2 positionXZ)
            {
                float noise = EffectFractalNoise(positionXZ * _PuddleScale + _Seed * 13.7);
                float threshold = 1.0 - _Coverage;
                return smoothstep(threshold, threshold + _EdgeSoftness, noise);
            }

            float2 RippleSlope(float2 positionXZ, float time)
            {
                float2 gridPosition = positionXZ * _RippleDensity;
                float2 cell = floor(gridPosition);
                float2 slope = float2(0.0, 0.0);

                [unroll]
                for (int offsetY = -1; offsetY <= 1; offsetY++)
                {
                    [unroll]
                    for (int offsetX = -1; offsetX <= 1; offsetX++)
                    {
                        float2 neighbour = cell + float2(offsetX, offsetY);
                        float2 center = neighbour + EffectHash22(neighbour + _Seed);
                        float phase = frac(time * _RippleSpeed + EffectHash21(neighbour + 1.7));
                        float2 delta = gridPosition - center;
                        float distanceToCenter = length(delta);
                        float ringCoordinate = (distanceToCenter - phase * RippleMaxRadius) / RippleRingWidth;
                        float ring = abs(ringCoordinate) < 1.0 ? sin(ringCoordinate * PI) : 0.0;
                        float fade = (1.0 - phase) * (1.0 - phase);
                        slope += delta / max(distanceToCenter, 0.0001) * ring * fade;
                    }
                }

                return slope;
            }

            float2 WorldToScreenUV(float3 positionWS, out float eyeDepth)
            {
                float4 positionCS = TransformWorldToHClip(positionWS);
                float4 screenPosition = ComputeScreenPos(positionCS);
                eyeDepth = positionCS.w;
                return screenPosition.xy / max(screenPosition.w, 0.0001);
            }

            bool IsOnScreen(float2 screenUV)
            {
                return all(screenUV > 0.0) && all(screenUV < 1.0);
            }

            bool IsBehindScene(float2 screenUV, float rayDepth)
            {
                float sceneDepth = LinearEyeDepth(SampleSceneDepth(screenUV), _ZBufferParams);
                float penetration = rayDepth - sceneDepth;
                return penetration > 0.0 && penetration < _TraceThickness;
            }

            float3 TraceReflection(float3 originWS, float3 directionWS, float jitter)
            {
                float previousDistance = 0.0;
                float3 hit = float3(0.0, 0.0, 0.0);

                [loop]
                for (int step = 1; step <= TraceStepCount; step++)
                {
                    float progress = (step - 1.0 + jitter) / TraceStepCount;
                    float rayDistance = _TraceDistance * progress * progress + 0.05;
                    float rayDepth;
                    float2 screenUV = WorldToScreenUV(originWS + directionWS * rayDistance, rayDepth);
                    if (rayDepth <= _ProjectionParams.y || !IsOnScreen(screenUV))
                    {
                        break;
                    }

                    if (IsBehindScene(screenUV, rayDepth))
                    {
                        float nearDistance = previousDistance;
                        float farDistance = rayDistance;

                        [unroll]
                        for (int refine = 0; refine < RefineStepCount; refine++)
                        {
                            float middleDistance = (nearDistance + farDistance) * 0.5;
                            float middleDepth;
                            float2 middleUV = WorldToScreenUV(originWS + directionWS * middleDistance, middleDepth);
                            if (IsBehindScene(middleUV, middleDepth))
                            {
                                farDistance = middleDistance;
                                screenUV = middleUV;
                            }
                            else
                            {
                                nearDistance = middleDistance;
                            }
                        }

                        float2 edgeDistance = min(screenUV, 1.0 - screenUV);
                        hit = float3(screenUV, saturate(min(edgeDistance.x, edgeDistance.y) * ScreenEdgeFade));
                        break;
                    }

                    previousDistance = rayDistance;
                }

                return hit;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                half mask = PuddleMask(input.positionWS.xz);
                clip(mask - 0.001);

                float time = _Time.y;
                float2 slope = RippleSlope(input.positionWS.xz, time) * _RippleStrength;
                half3 normalWS = normalize(half3(input.normalWS) + half3(slope.x, 0.0, slope.y));
                half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                float3 reflectDirectionWS = reflect(-viewDirectionWS, normalWS);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float jitter = EffectHash21(input.positionCS.xy);
                float3 hit = TraceReflection(input.positionWS, reflectDirectionWS, jitter);
                half3 traced = SampleSceneColor(hit.xy);
                half3 environment = GlossyEnvironmentReflection(reflectDirectionWS, input.positionWS, 1.0 - _Smoothness, 1.0, screenUV);
                half3 reflection = lerp(environment, traced, hit.z) * _ReflectionTint.rgb;

                half facing = saturate(dot(normalWS, viewDirectionWS));
                half fresnel = lerp(_FacingReflection, 1.0, pow(1.0 - facing, 5.0));
                half3 color = lerp(_WaterColor.rgb, reflection, fresnel * _ReflectionStrength);
                color = MixFog(color, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor));
                return half4(color, mask);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
