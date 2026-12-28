#ifndef NIGHT_HOTEL_EFFECT_LIT_INPUT_INCLUDED
#define NIGHT_HOTEL_EFFECT_LIT_INPUT_INCLUDED

#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
#include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/SurfaceInput.hlsl"
#include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

struct EffectAttributes
{
    float4 positionOS : POSITION;
    float3 normalOS : NORMAL;
    float4 tangentOS : TANGENT;
    float2 uv : TEXCOORD0;
    UNITY_VERTEX_INPUT_INSTANCE_ID
};

struct EffectVaryings
{
    float4 positionCS : SV_POSITION;
    float2 uv : TEXCOORD0;
    float3 positionWS : TEXCOORD1;
    half3 normalWS : TEXCOORD2;
    half4 tangentWS : TEXCOORD3;
    half fogFactor : TEXCOORD4;
    float3 positionOS : TEXCOORD5;
    UNITY_VERTEX_INPUT_INSTANCE_ID
    UNITY_VERTEX_OUTPUT_STEREO
};

struct EffectFragmentInput
{
    float2 uv;
    float3 positionOS;
    float3 positionWS;
    half3 normalWS;
    half4 tangentWS;
    half3 viewDirectionWS;
    float4 positionCS;
};

EffectFragmentInput CreateEffectFragmentInput(EffectVaryings input)
{
    EffectFragmentInput fragmentInput;
    fragmentInput.uv = input.uv;
    fragmentInput.positionOS = input.positionOS;
    fragmentInput.positionWS = input.positionWS;
    fragmentInput.normalWS = normalize(input.normalWS);
    fragmentInput.tangentWS = input.tangentWS;
    fragmentInput.viewDirectionWS = GetWorldSpaceNormalizeViewDir(input.positionWS);
    fragmentInput.positionCS = input.positionCS;
    return fragmentInput;
}

half3 EffectWorldNormalToTangent(half3 normalWS, EffectFragmentInput input)
{
    half3 meshNormal = input.normalWS;
    half3 meshTangent = normalize(input.tangentWS.xyz);
    half3 meshBitangent = input.tangentWS.w * cross(meshNormal, meshTangent);
    return half3(dot(normalWS, meshTangent), dot(normalWS, meshBitangent), dot(normalWS, meshNormal));
}

float3 GetObjectOriginWS()
{
    return TransformObjectToWorld(float3(0.0, 0.0, 0.0));
}

static const float DerivativeEpsilon = 1e-12;

float3 HeightToNormalTS(float height, float2 uv, float strength)
{
    float2 uvDeltaX = ddx(uv);
    float2 uvDeltaY = ddy(uv);
    float heightDeltaX = ddx(height);
    float heightDeltaY = ddy(height);
    float determinant = uvDeltaX.x * uvDeltaY.y - uvDeltaX.y * uvDeltaY.x;
    if (abs(determinant) < DerivativeEpsilon)
    {
        return float3(0.0, 0.0, 1.0);
    }

    float heightPerU = (heightDeltaX * uvDeltaY.y - heightDeltaY * uvDeltaX.y) / determinant;
    float heightPerV = (heightDeltaY * uvDeltaX.x - heightDeltaX * uvDeltaY.x) / determinant;
    return normalize(float3(-heightPerU * strength, -heightPerV * strength, 1.0));
}

#endif
