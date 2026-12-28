#ifndef NIGHT_HOTEL_ANOMALY_EFFECT_INCLUDED
#define NIGHT_HOTEL_ANOMALY_EFFECT_INCLUDED

#include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

static const float AnomalyGlitchSliceChance = 0.55;
static const float AnomalyGlitchDropoutChance = 0.82;
static const float AnomalyRedChannelThreshold = 0.5;

float AnomalyGlitchStep()
{
    return floor(_Time.y * _GlitchRate);
}

float AnomalySliceRandom(float height, float salt)
{
    float slice = floor(height * _GlitchSliceDensity);
    return EffectHash21(float2(slice, AnomalyGlitchStep() + salt));
}

void AnomalyDisplace(inout float3 positionOS)
{
    if (_GlitchStrength <= 0.0)
    {
        return;
    }

    float sliceRandom = AnomalySliceRandom(positionOS.y, 0.0);
    float isShifted = step(1.0 - _GlitchStrength * AnomalyGlitchSliceChance, sliceRandom);
    float direction = AnomalySliceRandom(positionOS.y, 11.0) * 2.0 - 1.0;
    positionOS.x += isShifted * direction * _GlitchOffset * _GlitchStrength;
    positionOS.z += isShifted * AnomalySliceRandom(positionOS.y, 23.0) * _GlitchOffset * 0.3 * _GlitchStrength;
}

float AnomalyDissolveValue(float3 positionOS, float3 normalOS, float3 positionWS)
{
    float noise = EffectTriplanarNoise(positionOS, normalOS, _DissolveNoiseScale);
    float heightRange = max(_DissolveHeightMax - _DissolveHeightMin, 0.001);
    float height = saturate((positionWS.y - _DissolveHeightMin) / heightRange);
    float pattern = lerp(noise, height, _DissolveHeightBlend);
    float threshold = _DissolveAmount * (1.0 + _DissolveEdgeWidth);
    return pattern - threshold;
}

float AnomalyClipValue(float3 positionOS, float3 normalOS, float3 positionWS)
{
    float clipValue = 1.0;

    if (_DissolveAmount > 0.0)
    {
        clipValue = min(clipValue, AnomalyDissolveValue(positionOS, normalOS, positionWS));
    }

    if (_GlitchStrength > 0.0)
    {
        float blockRandom = EffectHash21(floor(positionOS.xy * _GlitchSliceDensity * 0.5) + AnomalyGlitchStep() * 7.0);
        clipValue = min(clipValue, step(blockRandom, 1.0 - _GlitchStrength * (1.0 - AnomalyGlitchDropoutChance)) - 0.5);
    }

    return clipValue;
}

half AnomalyDissolveEdge(float3 positionOS, float3 normalOS, float3 positionWS)
{
    if (_DissolveAmount <= 0.0)
    {
        return 0.0;
    }

    return 1.0 - saturate(AnomalyDissolveValue(positionOS, normalOS, positionWS) / max(_DissolveEdgeWidth, 0.0001));
}

half AnomalyGlitchBand(float3 positionOS, out half3 tint)
{
    float bandRandom = AnomalySliceRandom(positionOS.y, 41.0);
    tint = bandRandom > AnomalyRedChannelThreshold ? half3(1.0, 0.15, 0.25) : _GlitchColor.rgb;
    return step(1.0 - _GlitchStrength * 0.35, bandRandom) * _GlitchStrength;
}

half AnomalyGlitchScanline(float4 positionCS)
{
    half scanline = 0.5 + 0.5 * sin(positionCS.y * 1.7 + _Time.y * 40.0);
    return lerp(1.0, scanline, _GlitchStrength * 0.5);
}

half3 AnomalyApplyToColor(half3 color, float3 positionOS, float3 normalOS, float3 positionWS, float4 positionCS)
{
    if (_GlitchStrength > 0.0)
    {
        half3 tint;
        half band = AnomalyGlitchBand(positionOS, tint);
        color = color * AnomalyGlitchScanline(positionCS) + tint * band;
    }

    half edge = AnomalyDissolveEdge(positionOS, normalOS, positionWS);
    return lerp(color, _DissolveEdgeColor.rgb, edge);
}

#endif
