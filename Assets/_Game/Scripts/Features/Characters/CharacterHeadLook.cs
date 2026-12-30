using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterHeadLook : MonoBehaviour
    {
        private const float MinFlatLength = 0.05f;

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, BoxGroup("Limits"), Range(0f, 180f)] private float maxYaw = 65f;
        [SerializeField, BoxGroup("Limits"), Range(0f, 60f)] private float maxPitch = 35f;
        [SerializeField, BoxGroup("Blend"), Range(0f, 1f)] private float torsoShare;
        [SerializeField, BoxGroup("Blend"), Range(0f, 1f)] private float neckShare = 0.35f;
        [SerializeField, BoxGroup("Blend")] private float blendSpeed = 3f;
        [SerializeField, BoxGroup("Blend")] private float turnSmoothTime = 0.3f;
        [SerializeField, BoxGroup("Blend")] private float maxTurnSpeed = 140f;

        private Transform _head;
        private Transform _neck;
        private Transform _torso;
        private Transform _target;
        private Vector3 _headForward;
        private float _weight;
        private float _yaw;
        private float _pitch;
        private float _yawVelocity;
        private float _pitchVelocity;
        private float _bodyYaw;
        private bool _hasBodyYaw;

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
            _torso = animator.GetBoneTransform(HumanBodyBones.UpperChest);
            if (!_torso)
            {
                _torso = animator.GetBoneTransform(HumanBodyBones.Chest);
            }

            if (_head)
            {
                _headForward = Quaternion.Inverse(_head.rotation) * transform.forward;
            }
        }

        private void LateUpdate()
        {
            if (!_head)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            var bodyRotation = GetBodyRotation();
            KeepLookWhileBodyTurns(bodyRotation);
            Vector3 animatedDirection = _head.rotation * _headForward;
            _weight = Mathf.MoveTowards(_weight, _target ? 1f : 0f, blendSpeed * deltaTime);
            if (_weight <= 0f)
            {
                (_yaw, _pitch) = CalculateLookAngles(bodyRotation, animatedDirection);
                _yawVelocity = 0f;
                _pitchVelocity = 0f;
                return;
            }

            var (targetYaw, targetPitch) = _target ? CalculateLookAngles(bodyRotation, _target.position - _head.position) : (_yaw, _pitch);
            _yaw = Mathf.SmoothDamp(_yaw, targetYaw, ref _yawVelocity, turnSmoothTime, maxTurnSpeed, deltaTime);
            _pitch = Mathf.SmoothDamp(_pitch, targetPitch, ref _pitchVelocity, turnSmoothTime, maxTurnSpeed, deltaTime);

            Vector3 lookDirection = bodyRotation * Quaternion.Euler(_pitch, _yaw, 0f) * Vector3.forward;
            if (!HasFlatComponent(animatedDirection) || !HasFlatComponent(lookDirection))
            {
                return;
            }

            Quaternion lookDelta = Quaternion.LookRotation(lookDirection, Vector3.up) * Quaternion.Inverse(Quaternion.LookRotation(animatedDirection, Vector3.up));
            float smoothWeight = Mathf.SmoothStep(0f, 1f, _weight);
            float remainingShare = 1f;
            if (_torso)
            {
                RotateBone(_torso, lookDelta, smoothWeight * torsoShare);
                remainingShare -= torsoShare;
            }

            if (_neck)
            {
                RotateBone(_neck, lookDelta, smoothWeight * remainingShare * neckShare);
                remainingShare *= 1f - neckShare;
            }

            RotateBone(_head, lookDelta, smoothWeight * remainingShare);
        }

        private void KeepLookWhileBodyTurns(Quaternion bodyRotation)
        {
            float bodyYaw = bodyRotation.eulerAngles.y;
            if (_hasBodyYaw)
            {
                _yaw -= Mathf.DeltaAngle(_bodyYaw, bodyYaw);
            }

            _bodyYaw = bodyYaw;
            _hasBodyYaw = true;
        }

        private Quaternion GetBodyRotation()
        {
            Vector3 bodyForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up);
            return bodyForward.sqrMagnitude > Mathf.Epsilon ? Quaternion.LookRotation(bodyForward, Vector3.up) : Quaternion.identity;
        }

        private (float Yaw, float Pitch) CalculateLookAngles(Quaternion bodyRotation, Vector3 direction)
        {
            Vector3 localDirection = Quaternion.Inverse(bodyRotation) * direction;
            if (localDirection.sqrMagnitude <= Mathf.Epsilon)
            {
                return (0f, 0f);
            }

            float rawYaw = Mathf.Atan2(localDirection.x, localDirection.z) * Mathf.Rad2Deg;
            float flatLength = new Vector2(localDirection.x, localDirection.z).magnitude;
            float pitch = -Mathf.Atan2(localDirection.y, flatLength) * Mathf.Rad2Deg;
            return (Mathf.Clamp(rawYaw, -maxYaw, maxYaw), Mathf.Clamp(pitch, -maxPitch, maxPitch));
        }

        private static bool HasFlatComponent(Vector3 direction)
        {
            return new Vector2(direction.x, direction.z).sqrMagnitude > MinFlatLength * MinFlatLength * direction.sqrMagnitude;
        }

        private static void RotateBone(Transform bone, Quaternion lookDelta, float share)
        {
            bone.rotation = Quaternion.Slerp(Quaternion.identity, lookDelta, share) * bone.rotation;
        }
    }
}
