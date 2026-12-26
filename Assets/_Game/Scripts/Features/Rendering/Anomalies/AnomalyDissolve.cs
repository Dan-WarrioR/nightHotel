using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering.Anomalies
{
    public sealed class AnomalyDissolve : MonoBehaviour
    {
        private const float VisibleAmount = 0f;
        private const float HiddenAmount = 1f;
        private static readonly int DissolveAmountId = Shader.PropertyToID("_DissolveAmount");
        private static readonly int DissolveHeightMinId = Shader.PropertyToID("_DissolveHeightMin");
        private static readonly int DissolveHeightMaxId = Shader.PropertyToID("_DissolveHeightMax");

        [SerializeField, Required] private AnomalyMaterials materials;
        [SerializeField] private float duration = 1.8f;
        [SerializeField] private Ease ease = Ease.InOutSine;

        public bool IsHidden { get; private set; }

        private float _currentAmount;
        private float _targetAmount;
        private bool _isAcquired;
        private Tween _dissolve;

#if UNITY_EDITOR
        private void OnValidate()
        {
            materials ??= GetComponent<AnomalyMaterials>();
        }
#endif

        public void DissolveOut()
        {
            StartDissolve(HiddenAmount);
        }

        public void DissolveIn()
        {
            StartDissolve(VisibleAmount);
        }

        public void ToggleDissolve()
        {
            StartDissolve(_targetAmount > VisibleAmount ? VisibleAmount : HiddenAmount);
        }

        private void OnDestroy()
        {
            _dissolve.Stop();
            if (_isAcquired && materials)
            {
                materials.Release();
            }
        }

        private void StartDissolve(float targetAmount)
        {
            _dissolve.Stop();
            _targetAmount = targetAmount;
            EnsureAcquired();

            if (IsHidden && targetAmount < HiddenAmount)
            {
                Apply(HiddenAmount);
                materials.SetRenderingOff(false);
                IsHidden = false;
            }

            if (Mathf.Approximately(_currentAmount, targetAmount))
            {
                Finish();
                return;
            }

            float tweenDuration = duration * Mathf.Abs(targetAmount - _currentAmount);
            _dissolve = Tween.Custom(this, _currentAmount, targetAmount, tweenDuration, (effect, amount) => effect.Apply(amount), ease)
                .OnComplete(this, effect => effect.Finish());
        }

        private void Finish()
        {
            if (_targetAmount >= HiddenAmount)
            {
                IsHidden = true;
                materials.SetRenderingOff(true);
            }

            if (_isAcquired && (IsHidden || _currentAmount <= VisibleAmount))
            {
                _isAcquired = false;
                materials.Release();
            }
        }

        private void EnsureAcquired()
        {
            if (_isAcquired)
            {
                return;
            }

            _isAcquired = true;
            materials.Acquire();
            Apply(_currentAmount);
        }

        private void Apply(float amount)
        {
            _currentAmount = amount;
            Bounds bounds = materials.CalculateBounds();
            materials.SetFloat(DissolveAmountId, amount);
            materials.SetFloat(DissolveHeightMinId, bounds.min.y);
            materials.SetFloat(DissolveHeightMaxId, bounds.max.y);
        }
    }
}
