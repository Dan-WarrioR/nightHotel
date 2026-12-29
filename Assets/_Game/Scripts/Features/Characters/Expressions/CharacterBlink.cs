using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;
using UniVRM10;
using Random = UnityEngine.Random;

namespace NightHotel.Features.Characters.Expressions
{
    [RequireComponent(typeof(Vrm10Instance))]
    public sealed class CharacterBlink : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Vrm10Instance vrmInstance;
        [SerializeField, BoxGroup("Timing"), MinMaxSlider(0.5f, 10f, true)] private Vector2 interval = new(2f, 6f);
        [SerializeField, BoxGroup("Timing"), Range(0.05f, 0.5f)] private float blinkDuration = 0.15f;
        [SerializeField, BoxGroup("Timing"), Range(0.05f, 1f)] private float closeDuration = 0.2f;

        private CancellationTokenSource _lifetime;
        private Tween _blinkTween;
        private Tween _closeTween;
        private float _blinkWeight;
        private float _closedWeight;
        private bool _isClosed;

#if UNITY_EDITOR
        private void OnValidate()
        {
            vrmInstance ??= GetComponent<Vrm10Instance>();
        }
#endif

        public void Blink()
        {
            _blinkTween.Stop();
            _blinkTween = Tween.Custom(this, 0f, 1f, blinkDuration * 0.5f, (blink, weight) => blink.SetBlinkWeight(weight), cycles: 2, cycleMode: CycleMode.Yoyo);
        }

        public void CloseEyes()
        {
            _isClosed = true;
            FadeClosed(1f);
        }

        public void OpenEyes()
        {
            _isClosed = false;
            FadeClosed(0f);
        }

        private void OnEnable()
        {
            _lifetime = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            RunAsync(_lifetime.Token).Forget();
        }

        private void OnDisable()
        {
            _lifetime.Cancel();
            _lifetime.Dispose();
            _lifetime = null;
            _blinkTween.Stop();
            _closeTween.Stop();
            _isClosed = false;
            _blinkWeight = 0f;
            _closedWeight = 0f;
            ApplyWeight();
        }

        private async UniTaskVoid RunAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                var pause = TimeSpan.FromSeconds(Random.Range(interval.x, interval.y));
                if (await UniTask.Delay(pause, cancellationToken: cancellationToken).SuppressCancellationThrow())
                {
                    return;
                }

                if (!_isClosed)
                {
                    Blink();
                }
            }
        }

        private void FadeClosed(float targetWeight)
        {
            _closeTween.Stop();
            float duration = Mathf.Abs(targetWeight - _closedWeight) * closeDuration;
            if (duration <= 0f)
            {
                SetClosedWeight(targetWeight);
                return;
            }

            _closeTween = Tween.Custom(this, _closedWeight, targetWeight, duration, (blink, weight) => blink.SetClosedWeight(weight));
        }

        private void SetBlinkWeight(float weight)
        {
            _blinkWeight = weight;
            ApplyWeight();
        }

        private void SetClosedWeight(float weight)
        {
            _closedWeight = weight;
            ApplyWeight();
        }

        private void ApplyWeight()
        {
            vrmInstance.Runtime.Expression.SetWeight(ExpressionKey.Blink, Mathf.Max(_blinkWeight, _closedWeight));
        }
    }
}
