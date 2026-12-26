using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering.Anomalies
{
    public sealed class AnomalyPropertyFader : MonoBehaviour
    {
        private const float OffValue = 0f;

        [SerializeField, Required] private AnomalyMaterials materials;
        [SerializeField] private string propertyName = string.Empty;
        [SerializeField] private float onValue = 1f;
        [SerializeField, BoxGroup("Fade")] private float fadeInDuration = 0.5f;
        [SerializeField, BoxGroup("Fade")] private float fadeOutDuration = 0.5f;
        [SerializeField, BoxGroup("Fade")] private Ease fadeEase = Ease.InOutSine;
        [SerializeField, BoxGroup("Pulse")] private float pulseHoldDuration = 0.4f;

        public bool IsOn => _targetValue > OffValue;

        private int _propertyId;
        private float _currentValue;
        private float _targetValue;
        private bool _isAcquired;
        private Sequence _fade;

#if UNITY_EDITOR
        private void OnValidate()
        {
            materials ??= GetComponent<AnomalyMaterials>();
        }
#endif

        public void FadeIn()
        {
            FadeTo(onValue, fadeInDuration);
        }

        public void FadeOut()
        {
            FadeTo(OffValue, fadeOutDuration);
        }

        public void Toggle()
        {
            if (IsOn)
            {
                FadeOut();
                return;
            }

            FadeIn();
        }

        public void Pulse()
        {
            EnsureAcquired();
            _fade.Stop();
            _targetValue = OffValue;
            _fade = Sequence.Create(CreateTween(_currentValue, onValue, fadeInDuration))
                .ChainDelay(pulseHoldDuration)
                .Chain(CreateTween(onValue, OffValue, fadeOutDuration))
                .ChainCallback(this, fader => fader.ReleaseIfOff());
        }

        private void Awake()
        {
            Debug.Assert(!string.IsNullOrWhiteSpace(propertyName), $"{name}: anomaly fader has no property name.", this);
            _propertyId = Shader.PropertyToID(propertyName);
        }

        private void OnDestroy()
        {
            _fade.Stop();
            if (_isAcquired && materials)
            {
                materials.Release();
            }
        }

        private void FadeTo(float value, float duration)
        {
            EnsureAcquired();
            _fade.Stop();
            _targetValue = value;
            _fade = Sequence.Create(CreateTween(_currentValue, value, duration))
                .ChainCallback(this, fader => fader.ReleaseIfOff());
        }

        private Tween CreateTween(float fromValue, float toValue, float duration)
        {
            return Tween.Custom(this, fromValue, toValue, duration, (fader, value) => fader.Apply(value), fadeEase);
        }

        private void EnsureAcquired()
        {
            if (_isAcquired)
            {
                return;
            }

            _isAcquired = true;
            materials.Acquire();
            materials.SetFloat(_propertyId, _currentValue);
        }

        private void ReleaseIfOff()
        {
            if (!_isAcquired || _currentValue > OffValue)
            {
                return;
            }

            _isAcquired = false;
            materials.Release();
        }

        private void Apply(float value)
        {
            _currentValue = value;
            materials.SetFloat(_propertyId, value);
        }
    }
}
