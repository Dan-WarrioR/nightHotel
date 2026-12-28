Shader "NightHotel/RainGlass"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.86, 0.9, 0.95, 1)
        _RainAmount ("Rain Amount", Range(0, 1)) = 1
        _BeadDensity ("Beads Per Meter", Float) = 22
        _RunColumns ("Running Drops Per Meter", Float) = 9
        _RunHeight ("Running Drop Travel (m)", Float) = 1.4
        _RainSpeed ("Rain Speed", Float) = 1
        _Refraction ("Refraction", Range(0, 0.1)) = 0.035
        _FogAmount ("Condensation", Range(0, 1)) = 0.65
        _FogBlur ("Condensation Blur", Range(0, 8)) = 4
        _FogColor ("Condensation Color", Color) = (0.6, 0.64, 0.68, 1)
        _Smoothness ("Smoothness", Range(0, 1)) = 0.92
        _ReflectionStrength ("Reflection Strength", Range(0, 1)) = 0.35
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" }

        Pass
        {
            Name "RainGlass"
            Tags { "LightMode" = "UniversalForward" }
            Blend One Zero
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
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _Tint;
                half _RainAmount;
                float _BeadDensity;
                float _RunColumns;
                float _RunHeight;
                float _RainSpeed;
                float _Refraction;
                half _FogAmount;
                half _FogBlur;
                half4 _FogColor;
                half _Smoothness;
                half _ReflectionStrength;
            CBUFFER_END

            static const int BlurTapCount = 8;
            static const float BeadMaxRadius = 0.32;
            static const float RunDropRadius = 0.22;
            static const float TrailLength = 0.45;

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float2 rainCoordinates : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half3 normalWS : TEXCOORD2;
                half fogFactor : TEXCOORD3;
                UNITY_VERTEX_INPUT_INSTANCE_ID
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float2 RainCoordinates(float3 positionWS, float3 normalWS)
            {
                float3 worldUp = float3(0.0, 1.0, 0.0);
                float3 across = cross(worldUp, normalWS);
                across = dot(across, across) > 0.0001 ? normalize(across) : float3(1.0, 0.0, 0.0);
                float3 relativeWS = positionWS - TransformObjectToWorld(float3(0.0, 0.0, 0.0));
                return float2(dot(relativeWS, across), relativeWS.y);
            }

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
                output.rainCoordinates = RainCoordinates(positionInputs.positionWS, output.normalWS);
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            float3 Beads(float2 uv, float time)
            {
                float2 gridUV = uv * float2(_BeadDensity, _BeadDensity);
                float2 cell = floor(gridUV);
                float2 local = frac(gridUV);
                float2 random = EffectHash22(cell);
                float radius = lerp(0.12, BeadMaxRadius, EffectHash21(cell + 7.3));
                float2 center = lerp(radius, 1.0 - radius, random);
                float life = saturate(sin(time * lerp(0.15, 0.4, random.x) + random.y * TWO_PI) * 1.6);
                radius *= life * step(1.0 - _RainAmount * 0.85, EffectHash21(cell + 3.1));

                float2 delta = local - center;
                float distanceSq = dot(delta, delta);
                float radiusSq = max(radius * radius, 0.00001);
                float lens = saturate(1.0 - distanceSq / radiusSq);
                float2 offset = -delta / max(radius, 0.0001) * lens;
                return float3(offset, step(distanceSq, radiusSq));
            }

            float3 RunningDrops(float2 coordinates, float time, float columns, float salt)
            {
                float columnCoordinate = coordinates.x * columns;
                float column = floor(columnCoordinate);
                float travelCoordinate = coordinates.y / max(_RunHeight, 0.01);
                float row = floor(travelCoordinate);
                float localY = frac(travelCoordinate);
                float2 cell = float2(column, row + salt * 31.0);
                float columnRandom = EffectHash21(cell);
                if (columnRandom > _RainAmount)
                {
                    return float3(0.0, 0.0, 0.0);
                }

                float period = lerp(2.5, 6.0, EffectHash21(cell + 9.1));
                float phase = frac(time / period + columnRandom * 5.0);
                float headY = 1.0 - pow(phase, 1.4);
                float wobble = sin(coordinates.y * 11.0 + columnRandom * 40.0) * 0.12 + sin(coordinates.y * 27.0 + columnRandom * 13.0) * 0.04;
                float pathX = 0.5 + (columnRandom - 0.5) * 0.5 + wobble;
                float deltaX = frac(columnCoordinate) - pathX;

                float aboveHead = (localY - headY) * _RunHeight;
                float2 headDelta = float2(deltaX, aboveHead * columns * 0.7);
                float headDistance = length(headDelta);
                float head = smoothstep(RunDropRadius, RunDropRadius * 0.6, headDistance);
                float2 headOffset = -headDelta / RunDropRadius * head;

                float trailMask = step(0.0, aboveHead) * (1.0 - smoothstep(0.0, TrailLength, aboveHead));
                float trailWidth = RunDropRadius * 0.6 * trailMask;
                float trailClear = smoothstep(trailWidth, trailWidth * 0.4, abs(deltaX)) * trailMask;

                float beadRow = frac(coordinates.y * columns * 2.2 + columnRandom * 3.0) - 0.5;
                float2 trailBeadDelta = float2(deltaX, beadRow * 0.45);
                float trailBeadRadius = RunDropRadius * 0.35 * trailMask * step(0.35, EffectHash21(float2(column, floor(coordinates.y * columns * 2.2))));
                float trailBead = smoothstep(trailBeadRadius, trailBeadRadius * 0.5, length(trailBeadDelta));
                float2 trailOffset = -trailBeadDelta / max(trailBeadRadius, 0.0001) * trailBead;

                return float3(headOffset + trailOffset, saturate(head + trailClear + trailBead));
            }

            half3 SampleBlurred(float2 screenUV, float radius)
            {
                half3 color = SampleSceneColor(screenUV);
                float2 texelSize = radius / _ScaledScreenParams.xy;

                [unroll]
                for (int tap = 0; tap < BlurTapCount; tap++)
                {
                    float angle = tap * (TWO_PI / BlurTapCount);
                    float2 direction = float2(cos(angle), sin(angle));
                    color += SampleSceneColor(screenUV + direction * texelSize);
                    color += SampleSceneColor(screenUV + direction * texelSize * 2.0);
                }

                return color / (BlurTapCount * 2 + 1);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float time = _Time.y * _RainSpeed;
                float2 coordinates = input.rainCoordinates;
                float3 beads = Beads(coordinates, time);
                float3 dropsNear = RunningDrops(coordinates, time, _RunColumns, 0.0);
                float3 dropsFar = RunningDrops(coordinates + float2(0.31, 0.53), time * 0.8, _RunColumns * 1.7, 17.0);

                float2 offset = beads.xy + dropsNear.xy + dropsFar.xy * 0.6;
                float clearMask = saturate(beads.z + dropsNear.z + dropsFar.z);

                float2 screenUV = GetNormalizedScreenSpaceUV(input.positionCS);
                float2 refractedUV = screenUV + offset * _Refraction;
                half fog = _FogAmount * (1.0 - clearMask);

                half3 sharp = SampleSceneColor(refractedUV);
                half3 blurred = lerp(SampleBlurred(refractedUV, _FogBlur), _FogColor.rgb * SampleSH(input.normalWS), fog * 0.35);
                half3 color = lerp(sharp, blurred, saturate(fog * 1.4)) * _Tint.rgb;

                half3 normalWS = normalize(input.normalWS + half3(offset.x, offset.y, 0.0) * 0.3);
                half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
                half fresnel = pow(1.0 - saturate(dot(normalWS, viewDirectionWS)), 4.0);
                half perceptualRoughness = 1.0 - _Smoothness;
                half3 reflectVector = reflect(-viewDirectionWS, normalWS);
                half3 reflection = GlossyEnvironmentReflection(reflectVector, input.positionWS, perceptualRoughness, 1.0, screenUV);

                Light mainLight = GetMainLight();
                half3 halfVector = normalize(mainLight.direction + viewDirectionWS);
                half specular = pow(saturate(dot(normalWS, halfVector)), 180.0) * clearMask * 4.0;

                color += reflection * lerp(0.05, 1.0, fresnel) * _ReflectionStrength;
                color += mainLight.color * specular * mainLight.distanceAttenuation;
                color = MixFog(color, InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor));
                return half4(color, 1.0);
            }
            ENDHLSL
        }
    }

    FallBack "Hidden/Universal Render Pipeline/FallbackError"
}
