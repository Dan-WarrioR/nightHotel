#ifndef NIGHT_HOTEL_EFFECT_LIT_PASSES_INCLUDED
#define NIGHT_HOTEL_EFFECT_LIT_PASSES_INCLUDED

#if defined(EFFECT_LIT_FORWARD_PASS)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DBuffer.hlsl"
#elif defined(EFFECT_LIT_SHADOW_PASS)
    #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Shadows.hlsl"
    float3 _LightDirection;
    float3 _LightPosition;
#endif

EffectVaryings EffectVertex(EffectAttributes input)
{
    EffectVaryings output = (EffectVaryings)0;
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_TRANSFER_INSTANCE_ID(input, output);
    UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(output);

    float2 uv = TRANSFORM_TEX(input.uv, _BaseMap);
    float3 positionOS = input.positionOS.xyz;
    EffectDisplace(positionOS, input.normalOS, uv);

    VertexPositionInputs positionInputs = GetVertexPositionInputs(positionOS);
    VertexNormalInputs normalInputs = GetVertexNormalInputs(input.normalOS, input.tangentOS);

    output.uv = uv;
    output.positionOS = positionOS;
    output.positionWS = positionInputs.positionWS;
    output.normalWS = normalInputs.normalWS;
    output.tangentWS = half4(normalInputs.tangentWS, input.tangentOS.w * GetOddNegativeScale());

#if defined(EFFECT_LIT_SHADOW_PASS)
    #if _CASTING_PUNCTUAL_LIGHT_SHADOW
        float3 lightDirectionWS = normalize(_LightPosition - positionInputs.positionWS);
    #else
        float3 lightDirectionWS = _LightDirection;
    #endif
    float4 positionCS = TransformWorldToHClip(ApplyShadowBias(positionInputs.positionWS, normalInputs.normalWS, lightDirectionWS));
    output.positionCS = ApplyShadowClamping(positionCS);
#else
    output.positionCS = positionInputs.positionCS;
    output.fogFactor = ComputeFogFactor(positionInputs.positionCS.z);
#endif

    return output;
}

half3 EffectSurfaceNormalWS(EffectVaryings input, half3 normalTS)
{
#if defined(_NORMALMAP)
    float tangentSign = input.tangentWS.w;
    float3 bitangent = tangentSign * cross(input.normalWS.xyz, input.tangentWS.xyz);
    half3x3 tangentToWorld = half3x3(input.tangentWS.xyz, bitangent, input.normalWS.xyz);
    return NormalizeNormalPerPixel(TransformTangentToWorld(normalTS, tangentToWorld));
#else
    return NormalizeNormalPerPixel(input.normalWS);
#endif
}

SurfaceData EffectBaseSurface(float2 uv)
{
    SurfaceData surface = (SurfaceData)0;
    half4 albedoAlpha = SampleAlbedoAlpha(uv, TEXTURE2D_ARGS(_BaseMap, sampler_BaseMap)) * _BaseColor;
    surface.albedo = albedoAlpha.rgb;
    surface.alpha = albedoAlpha.a;
    surface.metallic = _Metallic;
    surface.specular = half3(0.0, 0.0, 0.0);
    surface.smoothness = _Smoothness;
    surface.normalTS = SampleNormal(uv, TEXTURE2D_ARGS(_BumpMap, sampler_BumpMap), _BumpScale);
    surface.occlusion = 1.0;
    surface.emission = _EmissionColor.rgb;
    return surface;
}

#if defined(EFFECT_LIT_FORWARD_PASS)

half4 EffectForwardFragment(EffectVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);

    EffectFragmentInput fragmentInput = CreateEffectFragmentInput(input);
    clip(EffectClip(fragmentInput));

    SurfaceData surface = EffectBaseSurface(input.uv);
    EffectSurface(fragmentInput, surface);

    InputData inputData = (InputData)0;
    inputData.positionWS = input.positionWS;
    inputData.positionCS = input.positionCS;
    inputData.normalWS = EffectSurfaceNormalWS(input, surface.normalTS);
    inputData.viewDirectionWS = fragmentInput.viewDirectionWS;
    #if defined(MAIN_LIGHT_CALCULATE_SHADOWS)
        inputData.shadowCoord = TransformWorldToShadowCoord(input.positionWS);
    #endif
    inputData.fogCoord = InitializeInputDataFog(float4(input.positionWS, 1.0), input.fogFactor);
    inputData.bakedGI = SampleSH(inputData.normalWS);
    inputData.normalizedScreenSpaceUV = GetNormalizedScreenSpaceUV(input.positionCS);
    inputData.shadowMask = half4(1.0, 1.0, 1.0, 1.0);

    #if defined(_DBUFFER)
        ApplyDecalToSurfaceData(input.positionCS, surface, inputData);
    #endif

    half4 color = UniversalFragmentPBR(inputData, surface);
    color.rgb = MixFog(color.rgb, inputData.fogCoord);
    color.a = surface.alpha;
    return color;
}

#elif defined(EFFECT_LIT_SHADOW_PASS)

half4 EffectShadowFragment(EffectVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    clip(EffectClip(CreateEffectFragmentInput(input)));
    return 0;
}

#elif defined(EFFECT_LIT_DEPTH_PASS)

half EffectDepthFragment(EffectVaryings input) : SV_Target
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    clip(EffectClip(CreateEffectFragmentInput(input)));
    return input.positionCS.z;
}

#elif defined(EFFECT_LIT_DEPTH_NORMALS_PASS)

void EffectDepthNormalsFragment(
    EffectVaryings input
    , out half4 outNormalWS : SV_Target0
#ifdef _WRITE_RENDERING_LAYERS
    , out uint outRenderingLayers : SV_Target1
#endif
)
{
    UNITY_SETUP_INSTANCE_ID(input);
    UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(input);
    EffectFragmentInput fragmentInput = CreateEffectFragmentInput(input);
    clip(EffectClip(fragmentInput));

    SurfaceData surface = EffectBaseSurface(input.uv);
    EffectSurface(fragmentInput, surface);
    half3 normalWS = EffectSurfaceNormalWS(input, surface.normalTS);

    #if defined(_GBUFFER_NORMALS_OCT)
        float2 octNormalWS = PackNormalOctQuadEncode(normalWS);
        float2 remappedOctNormalWS = saturate(octNormalWS * 0.5 + 0.5);
        outNormalWS = half4(PackFloat2To888(remappedOctNormalWS), 0.0);
    #else
        outNormalWS = half4(normalWS, 0.0);
    #endif

    #ifdef _WRITE_RENDERING_LAYERS
        outRenderingLayers = EncodeMeshRenderingLayer();
    #endif
}

#endif

#endif
