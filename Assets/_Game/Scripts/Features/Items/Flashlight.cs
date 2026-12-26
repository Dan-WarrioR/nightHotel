using NightHotel.Features.Characters.IK.Poses;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Items
{
    public sealed class Flashlight : MonoBehaviour
    {
        private const float MinAimSqrDistance = 0.0001f;

        [SerializeField, Required, FoldoutGroup("References")] private Light beam;
        [SerializeField, Required, FoldoutGroup("References")] private Transform gripPoint;

        public Transform GripPoint => gripPoint;
        public bool IsOn { get; private set; }

#if UNITY_EDITOR
        private void OnValidate()
        {
            beam ??= GetComponentInChildren<Light>(true);
        }
#endif

        public void SetOn(bool isOn)
        {
            IsOn = isOn;
            beam.enabled = isOn;
        }

        public void AimAt(Vector3 worldPoint)
        {
            Vector3 direction = worldPoint - beam.transform.position;
            if (direction.sqrMagnitude > MinAimSqrDistance)
            {
                beam.transform.rotation = Quaternion.LookRotation(direction);
            }
        }

        private void Awake()
        {
            SetOn(false);
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (gripPoint)
            {
                IKGizmos.DrawHandTarget(gripPoint);
            }
        }
#endif
    }
}
