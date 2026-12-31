using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering
{
    public sealed class TransformShake : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Transform target;
        [SerializeField, BoxGroup("Shake")] private Vector3 rotationStrength = new(0f, 0f, 2f);
        [SerializeField, BoxGroup("Shake")] private float duration = 1.6f;
        [SerializeField, BoxGroup("Shake")] private float frequency = 30f;
        [SerializeField, BoxGroup("Shake")] private float startDelay;

        private Tween _shake;

#if UNITY_EDITOR
        private void OnValidate()
        {
            target ??= transform;
            duration = Mathf.Max(0.01f, duration);
            frequency = Mathf.Max(0.01f, frequency);
            startDelay = Mathf.Max(0f, startDelay);
        }
#endif

        public void Shake()
        {
            _shake.Complete();
            var settings = new ShakeSettings(rotationStrength, duration, frequency, enableFalloff: false, startDelay: startDelay);
            _shake = Tween.ShakeLocalRotation(target, settings);
        }

        public void Stop()
        {
            _shake.Complete();
        }

        private void OnDisable()
        {
            Stop();
        }
    }
}
