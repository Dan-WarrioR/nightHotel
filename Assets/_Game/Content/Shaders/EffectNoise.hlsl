#ifndef NIGHT_HOTEL_EFFECT_NOISE_INCLUDED
#define NIGHT_HOTEL_EFFECT_NOISE_INCLUDED

float EffectHash11(float value)
{
    value = frac(value * 0.1031);
    value *= value + 33.33;
    value *= value + value;
    return frac(value);
}

float EffectHash21(float2 value)
{
    float3 hashed = frac(float3(value.xyx) * 0.1031);
    hashed += dot(hashed, hashed.yzx + 33.33);
    return frac((hashed.x + hashed.y) * hashed.z);
}

float2 EffectHash22(float2 value)
{
    float3 hashed = frac(float3(value.xyx) * float3(0.1031, 0.1030, 0.0973));
    hashed += dot(hashed, hashed.yzx + 33.33);
    return frac((hashed.xx + hashed.yz) * hashed.zy);
}

float EffectValueNoise(float2 position)
{
    float2 cell = floor(position);
    float2 local = frac(position);
    float2 blend = local * local * (3.0 - 2.0 * local);

    float bottomLeft = EffectHash21(cell);
    float bottomRight = EffectHash21(cell + float2(1.0, 0.0));
    float topLeft = EffectHash21(cell + float2(0.0, 1.0));
    float topRight = EffectHash21(cell + float2(1.0, 1.0));

    return lerp(lerp(bottomLeft, bottomRight, blend.x), lerp(topLeft, topRight, blend.x), blend.y);
}

float EffectFractalNoise(float2 position)
{
    float sum = 0.0;
    float amplitude = 0.5;

    [unroll]
    for (int octave = 0; octave < 4; octave++)
    {
        sum += EffectValueNoise(position) * amplitude;
        position = position * 2.03 + 17.17;
        amplitude *= 0.5;
    }

    return sum / 0.9375;
}

float EffectTriplanarNoise(float3 positionWS, float3 normalWS, float scale)
{
    float3 weights = abs(normalWS);
    weights /= max(weights.x + weights.y + weights.z, 0.0001);

    float noiseX = EffectFractalNoise(positionWS.zy * scale);
    float noiseY = EffectFractalNoise(positionWS.xz * scale);
    float noiseZ = EffectFractalNoise(positionWS.xy * scale);
    return noiseX * weights.x + noiseY * weights.y + noiseZ * weights.z;
}

#endif
