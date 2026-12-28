Shader "NightHotel/Steam"
{
    Properties
    {
        [MainColor] _BaseColor ("Color", Color) = (0.95, 0.92, 0.9, 0.18)
        _AmbientBoost ("Ambient Boost", Range(0, 2)) = 0.45
        _NoiseScale ("Wisp Scale", Float) = 2.2
        _RiseSpeed ("Wisp Rise Speed", Float) = 0.35
        _WispThreshold ("Wisp Threshold", Range(0, 1)) = 0.35
        _EdgeSoftness ("Edge Softness", Range(0.05, 1)) = 0.7
        _CameraFadeDistance ("Camera Fade Distance", Float) = 0.2
    }

    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "Transparent" "RenderPipeline" = "UniversalPipeline" "IgnoreProjector" = "True" "PreviewType" = "Plane" }

        Pass
        {
            Name "Steam"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off

            HLSLPROGRAM
            #pragma vertex SteamVertex
            #pragma fragment SteamFragment
            #pragma multi_compile_fog
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half _AmbientBoost;
                float _NoiseScale;
                float _RiseSpeed;
                half _WispThreshold;
                half _EdgeSoftness;
                float _CameraFadeDistance;
            CBUFFER_END

            static const float2 WorldNoiseOffset = float2(7.0, 5.0);
            static const half WispFeather = 0.4;
            static const half MinimumFadeDistance = 0.0001;

            struct SteamAttributes
            {
                float4 positionOS : POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct SteamVaryings
            {
                float4 positionCS : SV_POSITION;
                half4 color : COLOR;
                float2 uv : TEXCOORD0;
                float3 positionWS : TEXCOORD1;
                half fogFactor : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            SteamVaryings SteamVertex(SteamAttributes input)
            {
                SteamVaryings output = (SteamVaryings)0;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

                VertexPositionInputs positionInputs = GetVertexPositionInputs(input.positionOS.xyz);
                output.positionCS = positionInputs.positionCS;
                output.positionWS = positionInputs.positionWS;
                output.color = input.color;
                output.uv = input.uv;
                output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
                return output;
            }

            half4 SteamFragment(SteamVaryings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

                float2 centered = input.uv * 2.0 - 1.0;
                half radial = saturate(1.0 - length(centered));
                half edge = smoothstep(0.0, _EdgeSoftness, radial);

                float2 worldOffset = input.positionWS.xz * WorldNoiseOffset;
                float2 noiseCoordinate = input.uv * _NoiseScale + worldOffset + float2(0.0, -_Time.y * _RiseSpeed);
                half wisps = smoothstep(_WispThreshold, _WispThreshold + WispFeather, EffectFractalNoise(noiseCoordinate));

                half cameraFade = saturate(distance(input.positionWS, _WorldSpaceCameraPos) / max(_CameraFadeDistance, MinimumFadeDistance));
                half alpha = _BaseColor.a * input.color.a * edge * wisps * cameraFade;

                half3 ambient = SampleSH(half3(0.0, 1.0, 0.0)) + _AmbientBoost;
                half3 color = _BaseColor.rgb * input.color.rgb * ambient;
                color = MixFog(color, input.fogFactor);
                return half4(color, alpha);
            }
            ENDHLSL
        }
    }

    FallBack Off
}
