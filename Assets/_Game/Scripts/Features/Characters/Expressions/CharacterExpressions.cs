using System.Collections.Generic;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;
using UniVRM10;

namespace NightHotel.Features.Characters.Expressions
{
    [RequireComponent(typeof(Vrm10Instance))]
    public sealed class CharacterExpressions : MonoBehaviour
    {
        private const string FaceRendererName = "Face";

        [SerializeField, Required, FoldoutGroup("References")] private Vrm10Instance vrmInstance;
        [SerializeField, Required, FoldoutGroup("References")] private SkinnedMeshRenderer faceRenderer;
        [SerializeField] private List<EmotionPreset> quickPresets = new();

        public EmotionPreset CurrentPreset { get; private set; }
        public SkinnedMeshRenderer FaceRenderer => faceRenderer;
        public IReadOnlyList<EmotionPreset> QuickPresets => quickPresets;

        private FaceShapeLayer _shapeLayer;
        private FaceMaterialLayer _materialLayer;
        private Tween _blendTween;

#if UNITY_EDITOR
        private void OnValidate()
        {
            vrmInstance ??= GetComponent<Vrm10Instance>();
            if (faceRenderer == null)
            {
                foreach (var skinnedRenderer in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (skinnedRenderer.name == FaceRendererName)
                    {
                        faceRenderer = skinnedRenderer;
                        break;
                    }
                }
            }
        }
#endif

        public void Play(EmotionPreset preset)
        {
            Debug.Assert(preset != null, "Emotion preset is null.", this);
            BeginBlend(preset, preset.Duration, preset.Ease);
        }

        public void ClearEmotion()
        {
            if (CurrentPreset != null)
            {
                BeginBlend(null, CurrentPreset.Duration, CurrentPreset.Ease);
            }
        }

        public void ApplyInstant(EmotionPreset preset)
        {
            BeginBlend(preset, 0f, Ease.Linear);
        }

        private void OnDestroy()
        {
            StopBlend();
        }

        private void BeginBlend(EmotionPreset preset, float duration, Ease ease)
        {
            _shapeLayer ??= new FaceShapeLayer(faceRenderer, vrmInstance);
            _materialLayer ??= new FaceMaterialLayer(faceRenderer);
            StopBlend();
            CurrentPreset = preset;
            _shapeLayer.SetTarget(preset);
            _materialLayer.SetTarget(preset);
            if (duration > 0f && Application.isPlaying)
            {
                _blendTween = Tween.Custom(this, 0f, 1f, duration, (expressions, progress) => expressions.Blend(progress), ease);
            }
            else
            {
                Blend(1f);
            }
        }

        private void Blend(float progress)
        {
            _shapeLayer.Blend(progress);
            _materialLayer.Blend(progress);
        }

        private void StopBlend()
        {
            if (_blendTween.isAlive)
            {
                _blendTween.Stop();
            }
        }
    }
}
