using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Rendering
{
    public sealed class TransformPunch : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Transform target;
        [SerializeField, BoxGroup("Punch")] private Vector3 relativeScaleStrength = new(0.1f, -0.15f, 0.1f);
        [SerializeField, BoxGroup("Punch")] private Vector3 rotationStrength;
        [SerializeField, BoxGroup("Punch")] private float duration = 0.3f;

        private Tween _scalePunch;
        private Tween _rotationPunch;

#if UNITY_EDITOR
        private void OnValidate()
        {
            target ??= transform;
            duration = Mathf.Max(0.01f, duration);
        }
#endif

        public void Punch()
        {
            _scalePunch.Complete();
            _rotationPunch.Complete();
            if (relativeScaleStrength != Vector3.zero)
            {
                _scalePunch = Tween.PunchScale(target, Vector3.Scale(target.localScale, relativeScaleStrength), duration);
            }

            if (rotationStrength != Vector3.zero)
            {
                _rotationPunch = Tween.PunchLocalRotation(target, rotationStrength, duration);
            }
        }

        private void OnDisable()
        {
            _scalePunch.Complete();
            _rotationPunch.Complete();
        }
    }
}
