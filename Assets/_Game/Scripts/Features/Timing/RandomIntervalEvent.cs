using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UltEvents;
using UnityEngine;
using Random = UnityEngine.Random;

namespace NightHotel.Features.Timing
{
    public sealed class RandomIntervalEvent : MonoBehaviour
    {
        [SerializeField, MinMaxSlider(0.1f, 60f, true)] private Vector2 interval = new(5f, 12f);
        [SerializeField] private UltEvent triggered = new();

        private CancellationTokenSource _lifetime;

        public void TriggerNow()
        {
            triggered.Invoke();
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

                TriggerNow();
            }
        }
    }
}
