using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Environment
{
    [ExecuteAlways]
    public sealed class PropShaderSettings : MonoBehaviour
    {
        private static readonly int ShadowFillId = Shader.PropertyToID("_PropShadowFill");
        private static readonly int LightBelowStepId = Shader.PropertyToID("_PropLightBelowStep");
        private static readonly int MainLightStrengthId = Shader.PropertyToID("_PropMainLightStrength");

        [SerializeField, BoxGroup("Shadows")] private Color shadowFill = new(0.293f, 0.248f, 0.366f);
        [SerializeField, BoxGroup("Shadows"), Range(0f, 1f)] private float lightBelowStep;
        [SerializeField, BoxGroup("Shadows"), Range(0f, 1f)] private float mainLightStrength;

#if UNITY_EDITOR
        private void OnValidate()
        {
            Apply();
        }
#endif

        private void OnEnable()
        {
            Apply();
        }

        private void Apply()
        {
            Shader.SetGlobalVector(ShadowFillId, shadowFill.linear);
            Shader.SetGlobalFloat(LightBelowStepId, lightBelowStep);
            Shader.SetGlobalFloat(MainLightStrengthId, mainLightStrength);
        }
    }
}
