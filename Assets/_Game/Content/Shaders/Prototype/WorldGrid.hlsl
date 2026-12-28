#ifndef NIGHT_HOTEL_WORLD_GRID_INCLUDED
#define NIGHT_HOTEL_WORLD_GRID_INCLUDED

float2 WorldGridUV(float3 positionOS, float3 normalOS)
{
    float3 positionWS = TransformObjectToWorld(positionOS);
    float3 normalWS = TransformObjectToWorldNormal(normalOS);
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

#endif
