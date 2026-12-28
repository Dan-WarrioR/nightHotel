#ifndef NIGHT_HOTEL_CHARACTER_EFFECTS_INCLUDED
#define NIGHT_HOTEL_CHARACTER_EFFECTS_INCLUDED

#include "Assets/_Game/Content/Shaders/Common/EffectNoise.hlsl"

half _EyePossession;
float _EyePart;
half4 _PossessedIrisColor;
half4 _PossessedScleraColor;

half _SpectralAmount;
half _SpectralOpacity;
half _SpectralFlicker;
half4 _SpectralTint;
half4 _SpectralRimColor;

half _TwitchStrength;
float4 _TwitchPivot;
float _TwitchNeckHeight;
float _TwitchRate;
float _TwitchAngle;
float _TwitchOffset;

half _FacelessAmount;
float _FacePart;
half4 _FacelessSkinColor;
float _FacelessNoiseScale;

half _FaceDistortAmount;
float4 _FaceDistortHeadPosition;
float4 _FaceDistortForward;
float _FaceDistortRadius;
float _FaceDistortTwist;
float _FaceDistortDrag;
float _FaceDistortUpOffset;
float _FaceDistortForwardOffset;
float _FaceDistortWobbleSpeed;

half _ShadowAmount;
half4 _ShadowColor;
half4 _ShadowEyeColor;
float _ShadowEdgeNoiseScale;
float _ShadowEdgeSpeed;
half _ShadowEdgeWidth;

static const float EyePartSclera = 1.0;
static const float EyePartIris = 2.0;
static const float EyePartHighlight = 3.0;
static const float FacePartFeature = 1.0;
static const float FacePartHidden = 2.0;
static const float PartTolerance = 0.5;
static const float HideThreshold = 0.5;
static const float TwitchStillChance = 0.35;
static const float FacelessSmear = 0.15;
static const float FaceBackLimit = -0.03;

bool IsEyePart(float part)
{
    return abs(_EyePart - part) < PartTolerance;
}

bool IsFacePart(float part)
{
    return abs(_FacePart - part) < PartTolerance;
}

float3 RotateAroundAxis(float3 vec, float3 axis, float angle)
{
    float sine = sin(angle);
    float cosine = cos(angle);
    return vec * cosine + cross(axis, vec) * sine + axis * dot(axis, vec) * (1.0 - cosine);
}

float3 CharacterTwitch(float3 positionWS)
{
    if (_TwitchStrength <= 0.0)
    {
        return positionWS;
    }

    float weight = smoothstep(_TwitchNeckHeight - 0.02, _TwitchNeckHeight + 0.05, positionWS.y) * _TwitchStrength;
    float twitchStep = floor(_Time.y * _TwitchRate);
    float isMoving = step(TwitchStillChance, EffectHash11(twitchStep + 0.7));
    float3 axis = normalize(float3(EffectHash11(twitchStep + 1.3), EffectHash11(twitchStep + 2.9), EffectHash11(twitchStep + 4.1)) - 0.5 + 0.0001);
    float angle = radians(_TwitchAngle) * (EffectHash11(twitchStep + 5.7) * 2.0 - 1.0) * weight * isMoving;
    float3 offset = (float3(EffectHash11(twitchStep + 6.2), EffectHash11(twitchStep + 7.5), EffectHash11(twitchStep + 8.8)) - 0.5) * 2.0 * _TwitchOffset * weight * isMoving;

    float3 relative = RotateAroundAxis(positionWS - _TwitchPivot.xyz, axis, angle);
    return _TwitchPivot.xyz + relative + offset;
}

float3 CharacterFaceDistort(float3 positionWS)
{
    if (_FaceDistortAmount <= 0.0)
    {
        return positionWS;
    }

    float3 forward = normalize(_FaceDistortForward.xyz + float3(0.0, 0.0, 0.0001));
    float3 center = _FaceDistortHeadPosition.xyz + float3(0.0, _FaceDistortUpOffset, 0.0);
    float3 offset = positionWS - center;
    float depth = dot(offset, forward);
    float3 planar = offset - forward * depth;
    float radius = length(planar);

    float falloff = saturate(1.0 - radius / max(_FaceDistortRadius, 0.001));
    falloff *= falloff * smoothstep(FaceBackLimit, _FaceDistortForwardOffset, depth);
    float wobble = 0.8 + 0.2 * sin(_Time.y * _FaceDistortWobbleSpeed) + 0.1 * sin(_Time.y * _FaceDistortWobbleSpeed * 2.7);
    float angle = radians(_FaceDistortTwist) * _FaceDistortAmount * falloff * wobble;

    float3 twisted = RotateAroundAxis(planar, forward, angle);
    float3 drag = float3(0.0, -1.0, 0.0) * _FaceDistortDrag * _FaceDistortAmount * falloff * saturate(-planar.y / max(_FaceDistortRadius, 0.001) + 0.5);
    return center + forward * depth + twisted + drag;
}

float3 CharacterDisplace(float3 positionWS)
{
    return CharacterFaceDistort(CharacterTwitch(positionWS));
}

bool HasCharacterDisplacement()
{
    return _TwitchStrength > 0.0 || _FaceDistortAmount > 0.0;
}

float BayerThreshold(float2 pixel)
{
    uint2 cell = uint2(pixel) % 4;
    static const float bayer[16] = { 0.0, 8.0, 2.0, 10.0, 12.0, 4.0, 14.0, 6.0, 3.0, 11.0, 1.0, 9.0, 15.0, 7.0, 13.0, 5.0 };
    return (bayer[cell.y * 4 + cell.x] + 0.5) / 16.0;
}

half ViewRim(half3 normalWS, float3 positionWS)
{
    half3 viewDirectionWS = GetWorldSpaceNormalizeViewDir(positionWS);
    return 1.0 - saturate(abs(dot(normalWS, viewDirectionWS)));
}

float ShadowEdgeNoise(float3 positionWS)
{
    float2 coordinates = float2(positionWS.x + positionWS.z, positionWS.y) * _ShadowEdgeNoiseScale;
    return EffectFractalNoise(coordinates - float2(0.0, _Time.y * _ShadowEdgeSpeed));
}

float CharacterClipValue(float4 positionCS, float3 positionWS, half3 normalWS)
{
    float clipValue = 1.0;

    bool hidesHighlight = _EyePossession > HideThreshold || _ShadowAmount > HideThreshold;
    if (hidesHighlight && IsEyePart(EyePartHighlight))
    {
        clipValue = -1.0;
    }

    if (_FacelessAmount > HideThreshold && IsFacePart(FacePartHidden))
    {
        clipValue = -1.0;
    }

    if (_SpectralAmount > 0.0)
    {
        float flicker = 1.0 - _SpectralFlicker * _SpectralAmount * EffectHash11(floor(_Time.y * 12.0));
        float visibility = lerp(1.0, _SpectralOpacity, _SpectralAmount) * flicker;
        clipValue = min(clipValue, visibility - BayerThreshold(positionCS.xy));
    }

    if (_ShadowAmount > 0.0)
    {
        half edge = smoothstep(1.0 - _ShadowEdgeWidth, 1.0, ViewRim(normalWS, positionWS));
        clipValue = min(clipValue, ShadowEdgeNoise(positionWS) - edge * _ShadowAmount * 0.85);
    }

    return clipValue;
}

half3 ApplyFaceless(half3 color, half3 approximateLight, float2 uv)
{
    if (!IsFacePart(FacePartFeature))
    {
        return color;
    }

    float noise = EffectFractalNoise(uv * _FacelessNoiseScale);
    float reach = _FacelessAmount * (1.0 + FacelessSmear * 2.0) - FacelessSmear;
    half coverage = smoothstep(noise - FacelessSmear, noise + FacelessSmear, reach);
    return lerp(color, _FacelessSkinColor.rgb * approximateLight, coverage);
}

half3 ApplyPossessedEyes(half3 color)
{
    if (IsEyePart(EyePartSclera))
    {
        return lerp(color, _PossessedScleraColor.rgb, _EyePossession);
    }

    if (IsEyePart(EyePartIris))
    {
        return lerp(color, _PossessedIrisColor.rgb * (0.5 + Luminance(color)), _EyePossession);
    }

    return color;
}

half3 ApplySpectral(half3 color, half3 normalWS, float3 positionWS)
{
    half rim = pow(ViewRim(normalWS, positionWS), 3.0);
    half3 ghost = _SpectralTint.rgb * Luminance(color) * 1.3 + _SpectralRimColor.rgb * rim;
    return lerp(color, ghost, _SpectralAmount);
}

half3 ApplyShadowPerson(half3 color)
{
    half3 shadow = IsEyePart(EyePartIris) ? _ShadowEyeColor.rgb : _ShadowColor.rgb;
    return lerp(color, shadow, _ShadowAmount);
}

half3 CharacterApplyToColor(half3 color, half3 approximateLight, half3 normalWS, float3 positionWS, float2 uv)
{
    if (_FacelessAmount > 0.0)
    {
        color = ApplyFaceless(color, approximateLight, uv);
    }

    if (_EyePossession > 0.0)
    {
        color = ApplyPossessedEyes(color);
    }

    if (_SpectralAmount > 0.0)
    {
        color = ApplySpectral(color, normalWS, positionWS);
    }

    if (_ShadowAmount > 0.0)
    {
        color = ApplyShadowPerson(color);
    }

    return color;
}

#endif
