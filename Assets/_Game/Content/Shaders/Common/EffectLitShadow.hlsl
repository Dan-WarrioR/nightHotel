#pragma target 3.5

#pragma multi_compile_vertex _ _CASTING_PUNCTUAL_LIGHT_SHADOW

#pragma multi_compile_instancing
#include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DOTS.hlsl"

#define EFFECT_LIT_SHADOW_PASS
#include "Assets/_Game/Content/Shaders/Common/EffectLitPasses.hlsl"
