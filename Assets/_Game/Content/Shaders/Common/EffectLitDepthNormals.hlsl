#pragma target 3.5

#pragma shader_feature_local _NORMALMAP
#pragma multi_compile_fragment _ _GBUFFER_NORMALS_OCT
#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/RenderingLayers.hlsl"

#pragma multi_compile_instancing
#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

#define EFFECT_LIT_DEPTH_NORMALS_PASS
#include "Assets/_Game/Content/Shaders/Common/EffectLitPasses.hlsl"
