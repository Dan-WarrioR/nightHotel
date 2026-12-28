#ifndef NIGHT_HOTEL_EFFECT_WORLD_MAPPING_INCLUDED
#define NIGHT_HOTEL_EFFECT_WORLD_MAPPING_INCLUDED

static const half WorldMappingHorizontalThreshold = 0.5;
static const float WorldMappingMinimumTileSize = 0.001;

struct WorldMapping
{
    float2 uv;
    float3 tangentWS;
    float3 bitangentWS;
    bool isHorizontal;
};

WorldMapping CreateWorldMapping(float3 positionWS, half3 normalWS, float2 tileSize, float2 tileOffset)
{
    WorldMapping mapping;
    float3 absoluteNormal = abs(normalWS);
    mapping.isHorizontal = absoluteNormal.y > WorldMappingHorizontalThreshold;
    if (mapping.isHorizontal)
    {
        mapping.uv = positionWS.xz;
        mapping.tangentWS = float3(1.0, 0.0, 0.0);
        mapping.bitangentWS = float3(0.0, 0.0, 1.0);
    }
    else if (absoluteNormal.x > absoluteNormal.z)
    {
        mapping.uv = float2(positionWS.z, positionWS.y);
        mapping.tangentWS = float3(0.0, 0.0, 1.0);
        mapping.bitangentWS = float3(0.0, 1.0, 0.0);
    }
    else
    {
        mapping.uv = float2(positionWS.x, positionWS.y);
        mapping.tangentWS = float3(1.0, 0.0, 0.0);
        mapping.bitangentWS = float3(0.0, 1.0, 0.0);
    }

    mapping.uv = (mapping.uv + tileOffset) / max(tileSize, WorldMappingMinimumTileSize);
    return mapping;
}

half3 WorldMappingNormal(WorldMapping mapping, half3 surfaceNormalWS, half3 normalInMapping)
{
    return normalize(mapping.tangentWS * normalInMapping.x + mapping.bitangentWS * normalInMapping.y + surfaceNormalWS * normalInMapping.z);
}

#endif
