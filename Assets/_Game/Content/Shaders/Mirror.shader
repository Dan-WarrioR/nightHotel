Shader "NightHotel/Mirror"
{
    Properties
    {
        [HideInInspector][NoScaleOffset] _ReflectionTex ("Reflection", 2D) = "black" {}
        [HideInInspector] _ReflectionWeight ("Reflection Weight", Range(0, 1)) = 0
        _Tint ("Tint", Color) = (0.84, 0.82, 0.76, 1)
        _Reflectance ("Reflectance", Range(0, 1)) = 0.85
        _FallbackColor ("Fallback Color", Color) = (0.02, 0.022, 0.025, 1)
        _FallbackProbeStrength ("Fallback Probe Strength", Range(0, 1)) = 0.5
        _SmudgeScale ("Smudge Scale", Float) = 4
        _SmudgeStrength ("Smudge Strength", Range(0, 1)) = 0.45
        _SmudgeBlur ("Smudge Blur", Range(0, 6)) = 3.5
        _DustColor ("Dust Color", Color) = (0.5, 0.47, 0.42, 1)
        _DustStrength ("Dust Strength", Range(0, 1)) = 0.25
        _DistortionStrength ("Distortion", Range(0, 0.02)) = 0.003
        _EdgeWidth ("Tarnish Edge Width", Range(0, 0.5)) = 0.08
        _TarnishColor ("Tarnish Color", Color) = (0.22, 0.17, 0.1, 1)
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Geometry" "RenderType" = "Opaque" }

        HLSLINCLUDE
        #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

        CBUFFER_START(UnityPerMaterial)
            half4 _Tint;
            half4 _FallbackColor;
            half4 _DustColor;
            half4 _TarnishColor;
            half _ReflectionWeight;
            half _Reflectance;
            half _FallbackProbeStrength;
            float _SmudgeScale;
            half _SmudgeStrength;
            half _SmudgeBlur;
            half _DustStrength;
            float _DistortionStrength;
            float _EdgeWidth;
        CBUFFER_END
        ENDHLSL

        Pass
        {
            Name "Mirror"
            Tags { "LightMode" = "UniversalForward" }
            Cull Back
            ZWrite On

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fog

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"

            TEXTURE2D(_ReflectionTex);
            SAMPLER(sampler_ReflectionTex);

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 positionWS : TEXCOORD0;
                float3 normalWS : TEXCOORD1;
                float2 uv : TEXCOORD2;
                float2 noiseUv : TEXCOORD3;
                float fogFactor : TEXCOORD4;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            float Hash(float2 cell)
            {
                return frac(sin(dot(cell, float2(127.1, 311.7))) * 43758.5453);
            }

            float ValueNoise(float2 coordinates)
            {
                float2 cell = floor(coordinates);
                float2 local = frac(coordinates);
                float2 blend = local * local * (3.0 - 2.0 * local);
                float bottom = lerp(Hash(cell), Hash(cell + float2(1.0, 0.0)), blend.x);
                float top = lerp(Hash(cell + float2(0.0, 1.0)), Hash(cell + float2(1.0, 1.0)), blend.x);
                return lerp(bottom, top, blend.y);
            }

            float FractalNoise(float2 coordinates)
            {
                float value = 0.0;
                float amplitude = 0.5;
                for (int octave = 0; octave < 4; octave++)
                {
                    value += ValueNoise(coordinates) * amplitude;
                    coordinates = coordinates * 2.03 + 11.7;
                    amplitude *= 0.5;
                }

                return value / 0.9375;
            }

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                output.uv = input.uv;
                float2 objectScale = float2(length(GetObjectToWorldMatrix()._m00_m10_m20), length(GetObjectToWorldMatrix()._m01_m11_m21));
                output.noiseUv = input.uv * objectScale * _SmudgeScale;
                output.fogFactor = ComputeFogFactor(output.positionCS.z);
                return output;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);

                float smudgeNoise = FractalNoise(input.noiseUv);
                half smudge = saturate((smudgeNoise - 0.45) * 2.5) * _SmudgeStrength;
                float2 distortion = float2(ValueNoise(input.noiseUv * 2.3 + 17.1), ValueNoise(input.noiseUv * 2.3 + 41.7)) - 0.5;

                float2 screenUv = GetNormalizedScreenSpaceUV(input.positionCS) + distortion * 2.0 * _DistortionStrength;
                half3 reflection = SAMPLE_TEXTURE2D_LOD(_ReflectionTex, sampler_ReflectionTex, screenUv, smudge * _SmudgeBlur).rgb;

                half3 reflectVector = reflect(-viewDirectionWS, normalWS);
                half3 probe = GlossyEnvironmentReflection(reflectVector, smudge, 1.0);
                half3 fallback = _FallbackColor.rgb + probe * _FallbackProbeStrength;

                half3 mirrorColor = lerp(fallback, reflection, _ReflectionWeight);
                half grazing = pow(1.0 - saturate(dot(normalWS, viewDirectionWS)), 5.0);
                half3 color = mirrorColor * _Tint.rgb * lerp(_Reflectance, 1.0, grazing);

                half3 dust = _DustColor.rgb * SampleSH(normalWS);
                color = lerp(color, dust, smudge * _DustStrength);

                float edgeDistance = min(min(input.uv.x, 1.0 - input.uv.x), min(input.uv.y, 1.0 - input.uv.y));
                float edgeNoise = FractalNoise(input.noiseUv * 1.7 + 7.3) - 0.5;
                half tarnish = 1.0 - smoothstep(0.0, _EdgeWidth, edgeDistance + edgeNoise * _EdgeWidth);
                color = lerp(color, color * _TarnishColor.rgb, tarnish);

                color = MixFog(color, input.fogFactor);
                return half4(color, 1.0);
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthOnly"
            Tags { "LightMode" = "DepthOnly" }
            ZWrite On
            ColorMask R
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthVertex
            #pragma fragment DepthFragment
            #pragma multi_compile_instancing

            struct Attributes
            {
                float4 positionOS : POSITION;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                return output;
            }

            half DepthFragment(Varyings input) : SV_Target
            {
                return input.positionCS.z;
            }
            ENDHLSL
        }

        Pass
        {
            Name "DepthNormals"
            Tags { "LightMode" = "DepthNormals" }
            ZWrite On
            Cull Back

            HLSLPROGRAM
            #pragma vertex DepthNormalsVertex
            #pragma fragment DepthNormalsFragment
            #pragma multi_compile_instancing
            #pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT

            struct Attributes
            {
                float4 positionOS : POSITION;
                float3 normalOS : NORMAL;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 normalWS : TEXCOORD0;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings DepthNormalsVertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionCS = TransformObjectToHClip(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                return output;
            }

            half4 DepthNormalsFragment(Varyings input) : SV_Target
            {
                #if defined(_GBUFFER_NORMALS_OCT)
                    float3 normalWS = normalize(input.normalWS);
                    float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
                    float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
                    return half4(PackFloat2To888(remappedOctNormalWS), 0.0);
                #else
                    return half4(NormalizeNormalPerPixel(input.normalWS), 0.0);
                #endif
            }
            ENDHLSL
        }
    }
}
