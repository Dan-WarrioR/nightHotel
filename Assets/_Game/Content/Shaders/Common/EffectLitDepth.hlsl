#pragma target 3.5

#pragma multi_compile_instancing
#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

#define EFFECT_LIT_DEPTH_PASS
#include "Assets/_Game/Content/Shaders/Common/EffectLitPasses.hlsl"
