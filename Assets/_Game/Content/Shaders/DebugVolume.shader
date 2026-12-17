Shader "NightHotel/DebugVolume"
{
    Properties
    {
        _BaseColor ("Base Color", Color) = (0.8, 0.1, 0.1, 0.35)
        _LineColor ("Line Color", Color) = (0.95, 0.75, 0.25, 0.9)
        _GridSize ("Grid Size", Float) = 1
        _LineWidth ("Line Width", Range(0.001, 0.1)) = 0.015
        [NoScaleOffset] _LabelTex ("Label", 2D) = "black" {}
        _LabelSize ("Label Length", Float) = 1.2
        _LabelAngle ("Label Angle", Range(-90, 90)) = 30
        _LabelRowSpacing ("Label Row Spacing", Float) = 0.8
    }

    SubShader
    {
        Tags { "RenderPipeline" = "UniversalPipeline" "Queue" = "Transparent" "RenderType" = "Transparent" "IgnoreProjector" = "True" }

        Pass
        {
            Name "DebugVolume"
            Tags { "LightMode" = "UniversalForward" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back

            HLSLPROGRAM
            #pragma vertex Vertex
            #pragma fragment Fragment
            #pragma multi_compile_instancing

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            TEXTURE2D(_LabelTex);
            SAMPLER(sampler_LabelTex);

            CBUFFER_START(UnityPerMaterial)
                half4 _BaseColor;
                half4 _LineColor;
                float _GridSize;
                float _LineWidth;
                float _LabelSize;
                float _LabelAngle;
                float _LabelRowSpacing;
                float4 _LabelTex_TexelSize;
            CBUFFER_END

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
                UNITY_VERTEX_OUTPUT_STEREO
            };

            Varyings Vertex(Attributes input)
            {
                Varyings output;
                UNITY_SETUP_INSTANCE_ID(input);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);
                output.positionWS = TransformObjectToWorld(input.positionOS.xyz);
                output.normalWS = TransformObjectToWorldNormal(input.normalOS);
                output.positionCS = TransformWorldToHClip(output.positionWS);
                return output;
            }

            float2 ProjectOnDominantAxis(float3 positionWS, float3 normalWS)
            {
                float3 absoluteNormal = abs(normalWS);
                if (absoluteNormal.x >= absoluteNormal.y && absoluteNormal.x >= absoluteNormal.z)
                {
                    return float2(positionWS.z * sign(normalWS.x), positionWS.y);
                }

                if (absoluteNormal.z >= absoluteNormal.y)
                {
                    return float2(-positionWS.x * sign(normalWS.z), positionWS.y);
                }

                return positionWS.xz;
            }

            float GridLine(float2 coordinates)
            {
                float2 cellPosition = coordinates / _GridSize;
                float2 distanceToLine = abs(frac(cellPosition - 0.5) - 0.5) * _GridSize;
                float2 pixelWidth = max(fwidth(coordinates), 1e-5);
                float2 coverage = 1.0 - saturate((distanceToLine - _LineWidth * 0.5) / pixelWidth);
                return max(coverage.x, coverage.y);
            }

            half4 SampleLabelBands(float2 coordinates)
            {
                float angle = radians(_LabelAngle);
                float sine = sin(angle);
                float cosine = cos(angle);
                float2 rotated = float2(coordinates.x * cosine + coordinates.y * sine, coordinates.y * cosine - coordinates.x * sine);

                float labelHeight = _LabelSize * _LabelTex_TexelSize.w * _LabelTex_TexelSize.x;
                float row = floor(rotated.y / _LabelRowSpacing);
                float rowOffset = rotated.y - row * _LabelRowSpacing;
                float2 continuousUv = float2(rotated.x / _LabelSize + row * 0.5, rotated.y / labelHeight);
                float2 labelUv = float2(frac(continuousUv.x), rowOffset / labelHeight);

                half4 label = SAMPLE_TEXTURE2D_GRAD(_LabelTex, sampler_LabelTex, labelUv, ddx(continuousUv), ddy(continuousUv));
                return labelUv.y <= 1.0 ? label : half4(0.0, 0.0, 0.0, 0.0);
            }

            half4 Fragment(Varyings input) : SV_Target
            {
                float3 normalWS = normalize(input.normalWS);
                float2 coordinates = ProjectOnDominantAxis(input.positionWS, normalWS);

                half4 color = _BaseColor;
                color = lerp(color, _LineColor, GridLine(coordinates) * _LineColor.a);

                half4 label = SampleLabelBands(coordinates);
                color.rgb = lerp(color.rgb, label.rgb, label.a);
                color.a = max(color.a, label.a);
                return color;
            }
            ENDHLSL
        }
    }
}
