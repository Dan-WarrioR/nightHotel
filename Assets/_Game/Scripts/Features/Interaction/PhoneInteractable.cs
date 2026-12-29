using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using Sirenix.OdinInspector;
using UltEvents;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class PhoneInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField, BoxGroup("Ring"), Range(0.5f, 10f)] private float ringInterval = 3f;
        [SerializeField] private UltEvent rang = new();
        [SerializeField] private UltEvent answered = new();

        public bool IsRinging => _ringing != null;
        public bool CanInteract => IsRinging;

        private CancellationTokenSource _ringing;
        private UniTaskCompletionSource _answer;

        public void StartRinging()
        {
            if (IsRinging)
            {
                return;
            }

            _answer = new UniTaskCompletionSource();
            _ringing = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            RingAsync(_ringing.Token).Forget();
        }

        public void StopRinging()
        {
            if (!IsRinging)
            {
                return;
            }

            EndRinging().TrySetCanceled();
        }

        public void Answer()
        {
            if (!IsRinging)
            {
                return;
            }

            EndRinging().TrySetResult();
            answered.Invoke();
        }

        public bool Interact(Character interactor)
        {
            if (!IsRinging)
            {
                return false;
            }

            Answer();
            return true;
        }

        public async UniTask<bool> RingUntilAnsweredAsync(CancellationToken cancellationToken)
        {
            StartRinging();
            var answer = _answer;
            await using (cancellationToken.Register(StopRinging))
            {
                bool isCanceled = await answer.Task.SuppressCancellationThrow();
                return !isCanceled;
            }
        }

        private void OnDisable()
        {
            StopRinging();
        }

        private UniTaskCompletionSource EndRinging()
        {
            var answer = _answer;
            _ringing.Cancel();
            _ringing.Dispose();
            _ringing = null;
            _answer = null;
            return answer;
        }

        private async UniTaskVoid RingAsync(CancellationToken cancellationToken)
        {
            while (true)
            {
                rang.Invoke();
                if (await UniTask.Delay(TimeSpan.FromSeconds(ringInterval), cancellationToken: cancellationToken).SuppressCancellationThrow())
                {
                    return;
                }
            }
        }
    }
}
