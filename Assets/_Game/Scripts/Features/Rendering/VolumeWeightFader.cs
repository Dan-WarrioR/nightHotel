using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.Rendering;

namespace NightHotel.Features.Rendering
{
    [RequireComponent(typeof(Volume))]
    public sealed class VolumeWeightFader : MonoBehaviour
    {
        private const float HiddenWeight = 0f;
        private const float FullWeight = 1f;

        [SerializeField, Required] private Volume volume;
        [SerializeField, BoxGroup("Fade")] private float fadeDuration = 0.6f;
        [SerializeField, BoxGroup("Fade")] private Ease fadeEase = Ease.InOutSine;
        [SerializeField, BoxGroup("Pulse")] private float pulseFadeInDuration = 0.05f;
        [SerializeField, BoxGroup("Pulse")] private float pulseHoldDuration = 0.25f;
        [SerializeField, BoxGroup("Pulse")] private float pulseFadeOutDuration = 0.35f;

        public bool IsOn => _targetWeight > HiddenWeight;

        private float _targetWeight;
        private Sequence _fade;

#if UNITY_EDITOR
        private void OnValidate()
        {
            volume ??= GetComponent<Volume>();
        }
#endif

        public void FadeIn()
        {
            FadeTo(FullWeight);
        }

        public void FadeOut()
        {
            FadeTo(HiddenWeight);
        }

        public void Toggle()
        {
            FadeTo(IsOn ? HiddenWeight : FullWeight);
        }

        public void Pulse()
        {
            _fade.Stop();
            _targetWeight = HiddenWeight;
            _fade = Sequence.Create(CreateWeightTween(volume.weight, FullWeight, pulseFadeInDuration, Ease.OutQuad))
                .ChainDelay(pulseHoldDuration)
                .Chain(CreateWeightTween(FullWeight, HiddenWeight, pulseFadeOutDuration, Ease.InQuad));
        }

        private void Awake()
        {
            _targetWeight = volume.weight;
        }

        private void OnDisable()
        {
            _fade.Stop();
        }

        private void FadeTo(float weight)
        {
            _fade.Stop();
            _targetWeight = weight;
            _fade = Sequence.Create(CreateWeightTween(volume.weight, weight, fadeDuration, fadeEase));
        }

        private Tween CreateWeightTween(float fromWeight, float toWeight, float duration, Ease ease)
        {
            return Tween.Custom(this, fromWeight, toWeight, duration, (fader, value) => fader.volume.weight = value, ease);
        }
    }
}
