using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterHeadLook : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, BoxGroup("Limits"), Range(0f, 90f)] private float maxYaw = 65f;
        [SerializeField, BoxGroup("Limits"), Range(0f, 60f)] private float maxPitch = 35f;
        [SerializeField, BoxGroup("Limits"), Range(90f, 180f)] private float loseSightAngle = 110f;
        [SerializeField, BoxGroup("Blend"), Range(0f, 1f)] private float neckShare = 0.35f;
        [SerializeField, BoxGroup("Blend")] private float blendSpeed = 3f;
        [SerializeField, BoxGroup("Blend")] private float turnSmoothTime = 0.3f;
        [SerializeField, BoxGroup("Blend")] private float maxTurnSpeed = 140f;

        private Transform _head;
        private Transform _neck;
        private Transform _target;
        private float _weight;
        private float _yaw;
        private float _pitch;
        private float _yawVelocity;
        private float _pitchVelocity;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
        }
#endif

        public void LookAt(Transform target)
        {
            _target = target;
        }

        public void StopLooking()
        {
            _target = null;
        }

        private void Awake()
        {
            Debug.Assert(animator.isHuman, "Head look needs a humanoid animator.", this);
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _neck = animator.GetBoneTransform(HumanBodyBones.Neck);
        }

        private void LateUpdate()
        {
            if (!_head)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            _weight = Mathf.MoveTowards(_weight, _target ? 1f : 0f, blendSpeed * deltaTime);
            if (_weight <= 0f)
            {
                _yaw = 0f;
                _pitch = 0f;
                return;
            }

            var bodyRotation = GetBodyRotation();
            var (targetYaw, targetPitch) = _target ? CalculateLookAngles(bodyRotation, _target.position) : (_yaw, _pitch);
            _yaw = Mathf.SmoothDamp(_yaw, targetYaw, ref _yawVelocity, turnSmoothTime, maxTurnSpeed, deltaTime);
            _pitch = Mathf.SmoothDamp(_pitch, targetPitch, ref _pitchVelocity, turnSmoothTime, maxTurnSpeed, deltaTime);

            Quaternion lookDelta = bodyRotation * Quaternion.Euler(_pitch, _yaw, 0f) * Quaternion.Inverse(bodyRotation);
            float smoothWeight = Mathf.SmoothStep(0f, 1f, _weight);
            if (_neck)
            {
                _neck.rotation = Quaternion.Slerp(Quaternion.identity, lookDelta, smoothWeight * neckShare) * _neck.rotation;
            }

            float headShare = _neck ? 1f - neckShare : 1f;
            _head.rotation = Quaternion.Slerp(Quaternion.identity, lookDelta, smoothWeight * headShare) * _head.rotation;
        }

        private Quaternion GetBodyRotation()
        {
            Vector3 bodyForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            return bodyForward.sqrMagnitude > Mathf.Epsilon ? Quaternion.LookRotation(bodyForward, Vector3.up) : Quaternion.identity;
        }

        private (float Yaw, float Pitch) CalculateLookAngles(Quaternion bodyRotation, Vector3 targetPosition)
        {
            Vector3 localDirection = Quaternion.Inverse(bodyRotation) * (targetPosition - _head.position);
            if (localDirection.sqrMagnitude <= Mathf.Epsilon)
            {
                return (0f, 0f);
            }

            float rawYaw = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;
            if (Mathf.Abs(rawYaw) > loseSightAngle)
            {
                return (0f, 0f);
            }

            float flatLength = new Vector2(localDirection.x, localDirection.z).magnitude;
            float pitch = -Mathf.Atan2(localDirection.y, flatLength) * Mathf.Rad2Deg;
            return (Mathf.Clamp(rawYaw, -maxYaw, maxYaw), Mathf.Clamp(pitch, -maxPitch, maxPitch));
        }
    }
}
