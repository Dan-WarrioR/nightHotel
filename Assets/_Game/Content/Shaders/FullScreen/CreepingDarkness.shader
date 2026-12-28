Shader "Hidden/NightHotel/CreepingDarkness"
{
    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" }
        ZWrite Off
        ZTest Always
        Cull Off
        Blend Off

        Pass
        {
            Name "CreepingDarkness"

            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Fragment

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.core/Runtime/Utilities/Blit.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
            #include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

            #define MAX_DARKNESS_SOURCES 4

            float4 _DarknessSources[MAX_DARKNESS_SOURCES];
            int _DarknessSourceCount;
            float4 _DarknessColor;
            float4 _DarknessParams;

            #define DARKNESS_EDGE_WIDTH _DarknessParams.x
            #define DARKNESS_NOISE_SCALE _DarknessParams.y
            #define DARKNESS_TENDRIL_REACH _DarknessParams.z
            #define DARKNESS_CREEP_SPEED _DarknessParams.w

            float WorldNoise(float3 positionWS)
            {
                float time = _Time.y * DARKNESS_CREEP_SPEED;
                float planeXZ = EffectFractalNoise(positionWS.xz * DARKNESS_NOISE_SCALE + time);
                float planeXY = EffectFractalNoise(positionWS.xy * DARKNESS_NOISE_SCALE - time * 0.7);
                float planeZY = EffectFractalNoise(positionWS.zy * DARKNESS_NOISE_SCALE + time * 0.4);
                return (planeXZ + planeXY + planeZY) / 3.0;
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
                float2 uv = input.texcoord;
                half3 color = SAMPLE_TEXTURE2D_X_LOD(_BlitTexture, sampler_LinearClamp, uv, 0).rgb;

                float rawDepth = SampleSceneDepth(uv);
                #if UNITY_REVERSED_Z
                    bool isBackground = rawDepth <= 0.0;
                #else
                    bool isBackground = rawDepth >= 1.0;
                #endif
                if (isBackground)
                {
                    return half4(color, 1.0);
                }

                float3 positionWS = ComputeWorldSpacePosition(uv, rawDepth, UNITY_MATRIX_I_VP);
                float noise = WorldNoise(positionWS);
                half coverage = 0.0;

                [unroll]
                for (int index = 0; index < MAX_DARKNESS_SOURCES; index++)
                {
                    if (index >= _DarknessSourceCount)
                    {
                        break;
                    }

                    float4 source = _DarknessSources[index];
                    float distanceToSource = length(positionWS - source.xyz);
                    float reach = source.w + (noise - 0.5) * DARKNESS_TENDRIL_REACH * saturate(source.w);
                    coverage = max(coverage, saturate((reach - distanceToSource) / max(DARKNESS_EDGE_WIDTH, 0.001)));
                }

                half rim = coverage * (1.0 - coverage) * 4.0;
                half3 darkened = lerp(color, _DarknessColor.rgb, coverage);
                darkened = lerp(darkened, darkened * 0.4, rim);
                return half4(darkened, 1.0);
            }
            ENDHLSL
        }
    }
}
