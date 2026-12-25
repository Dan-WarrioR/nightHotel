using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterFootPlacement : MonoBehaviour
    {
        private readonly struct FootProbe
        {
            public FootProbe(Vector3 position, Quaternion rotation, float lift, bool isGrounded, float groundOffset, Vector3 normal)
            {
                Position = position;
                Rotation = rotation;
                Lift = lift;
                IsGrounded = isGrounded;
                GroundOffset = groundOffset;
                Normal = normal;
            }

            public Vector3 Position { get; }
            public Quaternion Rotation { get; }
            public float Lift { get; }
            public bool IsGrounded { get; }
            public float GroundOffset { get; }
            public Vector3 Normal { get; }
        }

        private const int BaseLayerIndex = 0;
        private const float FallbackToeReach = 0.15f;

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterSeating seating;
        [SerializeField, BoxGroup("Ground")] private LayerMask groundMask = 1;
        [SerializeField, BoxGroup("Ground")] private float rayStartHeight = 0.5f;
        [SerializeField, BoxGroup("Ground")] private float maxStepDown = 0.45f;
        [SerializeField, BoxGroup("Ground")] private float maxStepUp = 0.45f;
        [SerializeField, BoxGroup("Feet")] private float liftRange = 0.08f;
        [SerializeField, BoxGroup("Feet")] private float toeTipExtension = 0.04f;
        [SerializeField, BoxGroup("Feet"), Range(0f, 1f)] private float rotationWeight = 0.8f;
        [SerializeField, BoxGroup("Blend")] private float pelvisSmoothTime = 0.08f;
        [SerializeField, BoxGroup("Blend")] private float stepSmoothTime = 0.12f;
        [SerializeField, BoxGroup("Blend")] private float enableBlendTime = 0.2f;

        private float _restAnkleHeight;
        private float _toeReach;
        private float _pelvisOffset;
        private float _pelvisVelocity;
        private float _smoothedRootHeight;
        private float _rootHeightVelocity;
        private float _blend;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
            seating ??= GetComponentInParent<CharacterSeating>();
            rayStartHeight = Mathf.Max(maxStepUp, rayStartHeight);
            liftRange = Mathf.Max(0.01f, liftRange);
            pelvisSmoothTime = Mathf.Max(0.01f, pelvisSmoothTime);
            stepSmoothTime = Mathf.Max(0.01f, stepSmoothTime);
            enableBlendTime = Mathf.Max(0.01f, enableBlendTime);
        }
#endif

        private void Awake()
        {
            var leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            var rightFoot = animator.GetBoneTransform(HumanBodyBones.RightFoot);
            _restAnkleHeight = Mathf.Min(HeightAboveRoot(leftFoot.position), HeightAboveRoot(rightFoot.position));
            Debug.Assert(_restAnkleHeight > 0f, "Feet must stand above the character root in the rest pose.", this);

            var leftToes = animator.GetBoneTransform(HumanBodyBones.LeftToes);
            Debug.Assert(leftToes, "Toe bones are missing, foot placement uses a default toe reach.", this);
            _toeReach = leftToes ? Vector3.Dot(leftToes.position - leftFoot.position, transform.forward) + toeTipExtension : FallbackToeReach;
            Debug.Assert(_toeReach > 0f, "Toes must point along the character's forward axis in the rest pose.", this);
            _smoothedRootHeight = RootHeight();
        }

        private void OnAnimatorIK(int layerIndex)
        {
            if (layerIndex != BaseLayerIndex)
            {
                return;
            }

            float deltaTime = Time.deltaTime;
            bool isActive = enabled && !seating.IsSeated;
            _blend = Mathf.MoveTowards(_blend, isActive ? 1f : 0f, deltaTime / enableBlendTime);
            float rootHeight = RootHeight();
            if (_blend <= 0f)
            {
                _pelvisOffset = 0f;
                _pelvisVelocity = 0f;
                _smoothedRootHeight = rootHeight;
                _rootHeightVelocity = 0f;
                return;
            }

            if (Mathf.Abs(_smoothedRootHeight - rootHeight) > maxStepUp + maxStepDown)
            {
                _smoothedRootHeight = rootHeight;
                _rootHeightVelocity = 0f;
            }

            _smoothedRootHeight = Mathf.SmoothDamp(_smoothedRootHeight, rootHeight, ref _rootHeightVelocity, stepSmoothTime, Mathf.Infinity, deltaTime);
            float stepLag = Mathf.Clamp(_smoothedRootHeight - rootHeight, -maxStepUp, maxStepDown);

            var left = Probe(AvatarIKGoal.LeftFoot);
            var right = Probe(AvatarIKGoal.RightFoot);
            float targetPelvisOffset = Mathf.Min(0f, Mathf.Min(RelativeGround(left, stepLag), RelativeGround(right, stepLag)));
            _pelvisOffset = Mathf.SmoothDamp(_pelvisOffset, targetPelvisOffset, ref _pelvisVelocity, pelvisSmoothTime, Mathf.Infinity, deltaTime);
            float bodyOffset = (stepLag + _pelvisOffset) * _blend;
            animator.bodyPosition += transform.up * bodyOffset;
            Place(AvatarIKGoal.LeftFoot, left, bodyOffset);
            Place(AvatarIKGoal.RightFoot, right, bodyOffset);
        }

        private FootProbe Probe(AvatarIKGoal goal)
        {
            Vector3 anklePosition = animator.GetIKPosition(goal);
            var rotation = animator.GetIKRotation(goal);
            float lift = HeightAboveRoot(anklePosition) - _restAnkleHeight;
            Vector3 toePosition = anklePosition + Vector3.ProjectOnPlane(transform.forward, transform.up).normalized * _toeReach;
            bool isAnkleGrounded = TryGround(anklePosition, out float ankleGround, out Vector3 ankleNormal);
            bool isToeGrounded = TryGround(toePosition, out float toeGround, out Vector3 toeNormal);
            if (!isAnkleGrounded && !isToeGrounded)
            {
                return new FootProbe(anklePosition, rotation, lift, false, 0f, transform.up);
            }

            bool isToeHigher = isToeGrounded && (!isAnkleGrounded || toeGround > ankleGround);
            return isToeHigher
                ? new FootProbe(anklePosition, rotation, lift, true, toeGround, toeNormal)
                : new FootProbe(anklePosition, rotation, lift, true, ankleGround, ankleNormal);
        }

        private bool TryGround(Vector3 footPosition, out float groundOffset, out Vector3 normal)
        {
            Vector3 up = transform.up;
            Vector3 rayOrigin = footPosition - up * (HeightAboveRoot(footPosition) - rayStartHeight);
            if (Physics.Raycast(rayOrigin, -up, out var hit, rayStartHeight + maxStepDown, groundMask, QueryTriggerInteraction.Ignore))
            {
                groundOffset = Mathf.Clamp(HeightAboveRoot(hit.point), -maxStepDown, maxStepUp);
                normal = hit.normal;
                return true;
            }

            groundOffset = 0f;
            normal = up;
            return false;
        }

        private void Place(AvatarIKGoal goal, FootProbe probe, float bodyOffset)
        {
            float plant = Plant(probe);
            float swingOffset = probe.IsGrounded ? Mathf.Max(bodyOffset, probe.GroundOffset - probe.Lift) : bodyOffset;
            float offset = Mathf.Lerp(swingOffset, probe.GroundOffset, plant);
            Vector3 up = transform.up;
            animator.SetIKPosition(goal, probe.Position + up * offset);
            animator.SetIKRotation(goal, Quaternion.FromToRotation(up, probe.Normal) * probe.Rotation);
            animator.SetIKPositionWeight(goal, _blend);
            animator.SetIKRotationWeight(goal, plant * rotationWeight * _blend);
        }

        private float RelativeGround(FootProbe probe, float stepLag)
        {
            return probe.IsGrounded ? (probe.GroundOffset - stepLag) * Plant(probe) : 0f;
        }

        private float Plant(FootProbe probe)
        {
            return probe.IsGrounded ? 1f - Mathf.Clamp01(probe.Lift / liftRange) : 0f;
        }

        private float RootHeight()
        {
            return Vector3.Dot(transform.position, transform.up);
        }

        private float HeightAboveRoot(Vector3 worldPosition)
        {
            return Vector3.Dot(worldPosition - transform.position, transform.up);
        }
    }
}
