using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering
{
    public sealed class MaterialPropertyFader : MonoBehaviour
    {
        [SerializeField, Required] private Renderer targetRenderer;
        [SerializeField] private string propertyName = string.Empty;
        [SerializeField, BoxGroup("Values")] private float offValue;
        [SerializeField, BoxGroup("Values")] private float onValue = 1f;
        [SerializeField, BoxGroup("Fade")] private float fadeDuration = 1f;
        [SerializeField, BoxGroup("Fade")] private Ease fadeEase = Ease.InOutSine;

        public bool IsOn { get; private set; }

        private MaterialPropertyBlock _propertyBlock;
        private int _propertyId;
        private float _currentValue;
        private Tween _fade;

#if UNITY_EDITOR
        private void OnValidate()
        {
            targetRenderer ??= GetComponent<Renderer>();
        }
#endif

        public void TurnOn()
        {
            FadeTo(true);
        }

        public void TurnOff()
        {
            FadeTo(false);
        }

        public void Toggle()
        {
            FadeTo(!IsOn);
        }

        private void Awake()
        {
            Debug.Assert(!string.IsNullOrWhiteSpace(propertyName), $"{name}: material property name is empty.", this);
            Debug.Assert(targetRenderer.sharedMaterial.HasFloat(propertyName), $"{name}: material has no float property {propertyName}.", this);
            _propertyBlock = new MaterialPropertyBlock();
            _propertyId = Shader.PropertyToID(propertyName);
            _currentValue = targetRenderer.sharedMaterial.GetFloat(_propertyId);
            IsOn = Mathf.Abs(_currentValue - onValue) < Mathf.Abs(_currentValue - offValue);
        }

        private void OnDisable()
        {
            _fade.Stop();
        }

        private void FadeTo(bool isOn)
        {
            _fade.Stop();
            IsOn = isOn;
            _fade = Tween.Custom(this, _currentValue, isOn ? onValue : offValue, fadeDuration, (fader, value) => fader.Apply(value), fadeEase);
        }

        private void Apply(float value)
        {
            _currentValue = value;
            targetRenderer.GetPropertyBlock(_propertyBlock);
            _propertyBlock.SetFloat(_propertyId, value);
            targetRenderer.SetPropertyBlock(_propertyBlock);
        }
    }
}
