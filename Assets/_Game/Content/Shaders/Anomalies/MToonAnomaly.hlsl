#ifndef NIGHT_HOTEL_MTOON_ANOMALY_INCLUDED
#define NIGHT_HOTEL_MTOON_ANOMALY_INCLUDED

half _DissolveAmount;
float _DissolveNoiseScale;
half _DissolveHeightBlend;
float _DissolveHeightMin;
float _DissolveHeightMax;
half _DissolveEdgeWidth;
half4 _DissolveEdgeColor;
half _GlitchStrength;
float _GlitchRate;
float _GlitchSliceDensity;
float _GlitchOffset;
half4 _GlitchColor;

#include "Assets/_Game/Content/Shaders/Anomalies/AnomalyEffect.hlsl"
#include "Assets/_Game/Content/Shaders/Anomalies/CharacterEffects.hlsl"

Attributes AnomalyDisplaceAttributes(Attributes input)
{
    AnomalyDisplace(input.vertex.xyz);
    if (HasCharacterDisplacement())
    {
        input.vertex.xyz = TransformWorldToObject(CharacterDisplace(TransformObjectToWorld(input.vertex.xyz)));
    }

    return input;
}

void AnomalyFillWorldData(inout Varyings output, Attributes displaced)
{
    output.positionWS = TransformObjectToWorld(displaced.vertex.xyz);
    output.normalWS = TransformObjectToWorldNormal(displaced.normalOS);
}

float AnomalyVaryingsClip(Varyings input)
{
    float3 positionOS = TransformWorldToObject(input.positionWS);
    half3 normalWS = normalize(input.normalWS);
    float3 normalOS = normalize(TransformWorldToObjectDir(normalWS));
    return min(AnomalyClipValue(positionOS, normalOS, input.positionWS), CharacterClipValue(input.pos, input.positionWS, normalWS));
}

#if defined(MTOON_ANOMALY_FORWARD)

static const half ToonShadeBrightness = 0.75;
static const half AmbientContribution = 0.6;

half3 ApproximateToonLight(half3 normalWS)
{
    Light mainLight = GetMainLight();
    half lambert = dot(normalWS, mainLight.direction);
    half shade = lerp(ToonShadeBrightness, 1.0, smoothstep(-0.05, 0.15, lambert));
    return mainLight.color * shade + SampleSH(normalWS) * AmbientContribution;
}

half3 AnomalyVaryingsColor(half3 color, Varyings input)
{
    float3 positionOS = TransformWorldToObject(input.positionWS);
    half3 normalWS = normalize(input.normalWS);
    float3 normalOS = normalize(TransformWorldToObjectDir(normalWS));
    color = CharacterApplyToColor(color, ApproximateToonLight(normalWS), normalWS, input.positionWS, input.uv);
    return AnomalyApplyToColor(color, positionOS, normalOS, input.positionWS, input.pos);
}

Varyings AnomalyMToonVertex(Attributes input)
{
    return MToonVertex(AnomalyDisplaceAttributes(input));
}

half4 AnomalyMToonFragment(FragmentInput fragmentInput) : SV_Target
{
    clip(AnomalyVaryingsClip(fragmentInput.varyings));
    half4 color = MToonFragment(fragmentInput);
    color.rgb = AnomalyVaryingsColor(color.rgb, fragmentInput.varyings);
    return color;
}

#elif defined(MTOON_ANOMALY_DEPTH_ONLY)

Varyings AnomalyMToonVertex(Attributes input)
{
    Attributes displaced = AnomalyDisplaceAttributes(input);
    Varyings output = MToonDepthOnlyVertex(displaced);
    AnomalyFillWorldData(output, displaced);
    return output;
}

half4 AnomalyMToonFragment(FragmentInput fragmentInput) : SV_Target
{
    clip(AnomalyVaryingsClip(fragmentInput.varyings));
    return MToonDepthOnlyFragment(fragmentInput);
}

#elif defined(MTOON_ANOMALY_DEPTH_NORMALS)

Varyings AnomalyMToonVertex(Attributes input)
{
    Attributes displaced = AnomalyDisplaceAttributes(input);
    Varyings output = MToonDepthNormalsVertex(displaced);
    output.positionWS = TransformObjectToWorld(displaced.vertex.xyz);
    return output;
}

half4 AnomalyMToonFragment(FragmentInput fragmentInput) : SV_Target
{
    clip(AnomalyVaryingsClip(fragmentInput.varyings));
    return MToonDepthNormalsFragment(fragmentInput);
}

#elif defined(MTOON_ANOMALY_SHADOW_CASTER)

Varyings AnomalyMToonVertex(Attributes input)
{
    Attributes displaced = AnomalyDisplaceAttributes(input);
    Varyings output = MToonShadowCasterVertex(displaced);
    AnomalyFillWorldData(output, displaced);
    return output;
}

half4 AnomalyMToonFragment(FragmentInput fragmentInput) : SV_Target
{
    clip(AnomalyVaryingsClip(fragmentInput.varyings));
    return MToonShadowCasterFragment(fragmentInput);
}

#endif

#endif
