using System.Threading;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterActions : MonoBehaviour
    {
        private const string LayerName = "Actions";

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, BoxGroup("Blend")] private float fadeDuration = 0.25f;

        public bool IsPlaying { get; private set; }

        private int _layerIndex;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
            fadeDuration = Mathf.Max(0.01f, fadeDuration);
        }
#endif

        public void Play(string stateName)
        {
            PlayAsync(stateName, destroyCancellationToken).Forget();
        }

        public async UniTask PlayAsync(string stateName, CancellationToken cancellationToken)
        {
            int stateHash = Animator.StringToHash(stateName);
            Debug.Assert(animator.HasState(_layerIndex, stateHash), $"The {LayerName} layer has no {stateName} state.", this);
            if (IsPlaying)
            {
                return;
            }

            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, destroyCancellationToken);
            IsPlaying = true;
            try
            {
                animator.Play(stateHash, _layerIndex, 0f);
                await FadeAsync(1f, lifetime.Token);
                await UniTask.WaitUntil(() => IsEnding(stateHash), cancellationToken: lifetime.Token);
                await FadeAsync(0f, lifetime.Token);
            }
            finally
            {
                IsPlaying = false;
                if (animator)
                {
                    animator.SetLayerWeight(_layerIndex, 0f);
                }
            }
        }

        private void Awake()
        {
            _layerIndex = animator.GetLayerIndex(LayerName);
            Debug.Assert(_layerIndex >= 0, $"Animator has no {LayerName} layer.", this);
            animator.SetLayerWeight(_layerIndex, 0f);
        }

        private bool IsEnding(int stateHash)
        {
            var stateInfo = animator.GetCurrentAnimatorStateInfo(_layerIndex);
            return stateInfo.shortNameHash == stateHash && stateInfo.normalizedTime >= 1f - fadeDuration / Mathf.Max(stateInfo.length, fadeDuration);
        }

        private async UniTask FadeAsync(float targetWeight, CancellationToken cancellationToken)
        {
            float weight = animator.GetLayerWeight(_layerIndex);
            while (!Mathf.Approximately(weight, targetWeight))
            {
                weight = Mathf.MoveTowards(weight, targetWeight, Time.deltaTime / fadeDuration);
                animator.SetLayerWeight(_layerIndex, weight);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
        }
    }
}
