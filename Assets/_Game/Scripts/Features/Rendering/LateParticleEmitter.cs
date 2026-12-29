using System.Threading;
using Cysharp.Threading.Tasks;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering
{
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class LateParticleEmitter : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private ParticleSystem particles;
        [SerializeField, Range(0f, 60f)] private float particlesPerSecond = 8f;
        [SerializeField] private float radius = 0.034f;

        private CancellationTokenSource _lifetime;
        private float _pending;

#if UNITY_EDITOR
        private void OnValidate()
        {
            particles ??= GetComponent<ParticleSystem>();
            radius = Mathf.Max(0f, radius);
        }
#endif

        private void OnEnable()
        {
            var emission = particles.emission;
            emission.enabled = false;
            _pending = 0f;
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
                if (await UniTask.Yield(PlayerLoopTiming.PostLateUpdate, cancellationToken).SuppressCancellationThrow())
                {
                    return;
                }

                EmitPending(Time.deltaTime);
            }
        }

        private void EmitPending(float deltaTime)
        {
            _pending += particlesPerSecond * deltaTime;
            int count = Mathf.FloorToInt(_pending);
            if (count == 0)
            {
                return;
            }

            _pending -= count;
            var startSpeed = particles.main.startSpeed;
            var source = transform;
            for (int index = 0; index < count; index++)
            {
                var disc = Random.insideUnitCircle * radius;
                var emitParams = new ParticleSystem.EmitParams
                {
                    position = source.TransformPoint(new Vector3(disc.x, 0f, disc.y)),
                    velocity = source.up * startSpeed.Evaluate(Random.value, Random.value),
                    applyShapeToPosition = false,
                };
                particles.Emit(emitParams, 1);
            }
        }
    }
}
