using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Seating
{
    public sealed class Seat : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Transform swivel;
        [SerializeField, BoxGroup("Look"), Range(0f, 170f)] private float maxYawOffset = 120f;
        [SerializeField, BoxGroup("Feet Up"), Range(0f, 90f)] private float feetUpMaxLookLeft = 30f;
        [SerializeField, BoxGroup("Feet Up"), Range(0f, 90f)] private float feetUpMaxLookRight = 55f;
        [SerializeField, BoxGroup("Feet Up"), Range(0f, 89f)] private float feetUpMaxLookUp = 30f;
        [SerializeField, BoxGroup("Feet Up"), Range(0f, 89f)] private float feetUpMaxLookDown = 80f;
        [SerializeField, BoxGroup("Armrests")] private Transform leftArmrest;
        [SerializeField, BoxGroup("Armrests")] private Transform rightArmrest;

        public float FacingYaw => transform.eulerAngles.y;
        public float MaxYawOffset => maxYawOffset;
        public float FeetUpLookCenterYaw => FacingYaw + (feetUpMaxLookRight - feetUpMaxLookLeft) * 0.5f;
        public float FeetUpMaxYawOffset => (feetUpMaxLookLeft + feetUpMaxLookRight) * 0.5f;
        public float FeetUpMaxLookUp => feetUpMaxLookUp;
        public float FeetUpMaxLookDown => feetUpMaxLookDown;
        public Transform LeftArmrest => leftArmrest;
        public Transform RightArmrest => rightArmrest;

        private Transform _occupant;
        private Quaternion _swivelOffset;

        public void Occupy(Transform occupant)
        {
            Debug.Assert(occupant != null, "Seat occupant is missing.", this);
            Debug.Assert(_occupant == null, "Seat is already occupied.", this);
            _occupant = occupant;
            _swivelOffset = Quaternion.Inverse(Quaternion.Euler(0f, FacingYaw, 0f)) * swivel.rotation;
        }

        private void LateUpdate()
        {
            if (_occupant == null)
            {
                return;
            }

            swivel.rotation = Quaternion.Euler(0f, _occupant.eulerAngles.y, 0f) * _swivelOffset;
        }
    }
}
