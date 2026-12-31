using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterAnimator : MonoBehaviour
    {
        private static readonly int MoveXHash = Animator.StringToHash("MoveX");
        private static readonly int MoveZHash = Animator.StringToHash("MoveZ");
        private static readonly int MoveSpeedHash = Animator.StringToHash("MoveSpeed");
        private static readonly int IsCrouchingHash = Animator.StringToHash("IsCrouching");
        private static readonly int IsSeatedHash = Animator.StringToHash("IsSeated");
        private static readonly int IsMovingHash = Animator.StringToHash("IsMoving");
        private static readonly int ExertionHash = Animator.StringToHash("Exertion");
        private static readonly int LookPitchHash = Animator.StringToHash("LookPitch");
        private static readonly int FeetUpHash = Animator.StringToHash("FeetUp");
        private const float LookTargetDistance = 10f;
        private const float MinMovingSpeed = 0.05f;
        private const float SideAngle = 90f;
        private const float HalfTurn = 180f;

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterSeating seating;
        [SerializeField, BoxGroup("Locomotion")] private float moveDampTime = 0.1f;
        [SerializeField, BoxGroup("Body Turn"), Range(0f, 60f)] private float maxBodyTurn = 35f;
        [SerializeField, BoxGroup("Body Turn"), Range(0f, 45f)] private float backwardSwitchHysteresis = 20f;
        [SerializeField, BoxGroup("Body Turn")] private float bodyTurnSmoothTime = 0.15f;
        [SerializeField, BoxGroup("Turn In Place"), Range(10f, 120f)] private float turnThreshold = 60f;
        [SerializeField, BoxGroup("Turn In Place"), Range(10f, 150f)] private float maxBodyLag = 90f;
        [SerializeField, BoxGroup("Turn In Place"), Range(0f, 30f)] private float turnSettleAngle = 4f;
        [SerializeField, BoxGroup("Turn In Place")] private float turnDegreesPerSecond = 220f;
        [SerializeField, BoxGroup("Turn In Place")] private float turnStepSpeed = 0.6f;
        [SerializeField, BoxGroup("Turn In Place")] private float followSmoothTime = 0.12f;
        [SerializeField, BoxGroup("Turn In Place"), Range(0f, 1f)] private float upperBodyFollow = 0.6f;
        [SerializeField, BoxGroup("Turn In Place")] private float upperBodyLockDuration = 0.25f;
        [SerializeField, BoxGroup("Seated")] private float feetUpSmoothTime = 0.4f;
        [SerializeField, BoxGroup("Breathing")] private float exertingSpeed = 3f;
        [SerializeField, BoxGroup("Breathing")] private float exertionRiseTime = 5f;
        [SerializeField, BoxGroup("Breathing")] private float exertionRecoveryTime = 8f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookWeight = 1f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookBodyWeight = 0.1f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookHeadWeight = 0.6f;
        [SerializeField, BoxGroup("Look At"), Range(0f, 1f)] private float lookClampWeight = 0.5f;

        public bool IsUpperBodyLocked { get; set; }
        public float FeetUpBlend => _feetUp;

        private readonly List<Transform> _spineBones = new();
        private Transform _head;
        private Transform _hips;
        private Quaternion _restLocalRotation;
        private bool _isMovingBackward;
        private bool _isTurningInPlace;
        private float _bodyTurn;
        private float _bodyTurnVelocity;
        private float _bodyYaw;
        private float _bodyYawVelocity;
        private float _yawOffset;
        private float _exertion;
        private float _upperBodyLock;
        private float _feetUp;
        private float _feetUpVelocity;
        private float _seatFacing;
        private float _swivelLock;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
            movement ??= GetComponentInParent<CharacterMovement>();
            look ??= GetComponentInParent<CharacterLook>();
            seating ??= GetComponentInParent<CharacterSeating>();
            bodyTurnSmoothTime = Mathf.Max(0.01f, bodyTurnSmoothTime);
            maxBodyLag = Mathf.Max(maxBodyLag, turnThreshold);
            turnSettleAngle = Mathf.Min(turnSettleAngle, turnThreshold);
            turnDegreesPerSecond = Mathf.Max(1f, turnDegreesPerSecond);
            followSmoothTime = Mathf.Max(0.01f, followSmoothTime);
            feetUpSmoothTime = Mathf.Max(0.01f, feetUpSmoothTime);
            exertionRiseTime = Mathf.Max(0.01f, exertionRiseTime);
            exertionRecoveryTime = Mathf.Max(0.01f, exertionRecoveryTime);
        }
#endif

        private void Awake()
        {
            _head = animator.GetBoneTransform(HumanBodyBones.Head);
            _hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            _restLocalRotation = transform.localRotation;
            _bodyYaw = movement.transform.eulerAngles.y;
            foreach (var bone in new[] { HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.UpperChest, })
            {
                var boneTransform = animator.GetBoneTransform(bone);
                if (boneTransform)
                {
                    _spineBones.Add(boneTransform);
                }
            }

            Debug.Assert(_spineBones.Count > 0, "Body turn needs at least a spine bone.", this);
            Debug.Assert(animator.cullingMode == AnimatorCullingMode.AlwaysAnimate, "Body turn rotates the animated pose every frame and needs AlwaysAnimate culling.", this);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            Vector3 localVelocity = movement.transform.InverseTransformDirection(movement.HorizontalVelocity);
            float speed = new Vector2(localVelocity.x, localVelocity.z).magnitude;
            bool isMoving = speed > MinMovingSpeed;
            float targetBodyTurn = 0f;

            if (!isMoving)
            {
                _isMovingBackward = false;
            }
            else
            {
                float moveAngle = Mathf.Atan2(localVelocity.x, localVelocity.z) * Mathf.Rad2Deg;
                float switchAngle = SideAngle + (_isMovingBackward ? -backwardSwitchHysteresis : backwardSwitchHysteresis);
                _isMovingBackward = Mathf.Abs(moveAngle) > switchAngle;
                if (!movement.IsCrouching && !seating.IsSeated)
                {
                    float legAngle = _isMovingBackward ? Mathf.DeltaAngle(HalfTurn, moveAngle) : moveAngle;
                    targetBodyTurn = Mathf.Clamp(legAngle, -maxBodyTurn, maxBodyTurn);
                }
            }

            float stepSpeed = UpdateFacing(isMoving, deltaTime);
            float exertionRate = speed >= exertingSpeed ? 1f / exertionRiseTime : -1f / exertionRecoveryTime;
            _exertion = Mathf.Clamp01(_exertion + exertionRate * deltaTime);
            _upperBodyLock = Mathf.MoveTowards(_upperBodyLock, IsUpperBodyLocked ? 1f : 0f, deltaTime / Mathf.Max(upperBodyLockDuration, Mathf.Epsilon));
            _bodyTurn = Mathf.SmoothDampAngle(_bodyTurn, targetBodyTurn, ref _bodyTurnVelocity, bodyTurnSmoothTime, Mathf.Infinity, deltaTime);
            float targetFeetUp = seating.IsFeetUp ? 1f : 0f;
            _feetUp = Mathf.SmoothDamp(_feetUp, targetFeetUp, ref _feetUpVelocity, feetUpSmoothTime, Mathf.Infinity, deltaTime);
            _seatFacing = Mathf.MoveTowards(_seatFacing, seating.IsBodyFacingSeat ? 1f : 0f, deltaTime / Mathf.Max(upperBodyLockDuration, Mathf.Epsilon));
            _swivelLock = Mathf.MoveTowards(_swivelLock, seating.IsSwivelLocked ? 1f : 0f, deltaTime / Mathf.Max(upperBodyLockDuration, Mathf.Epsilon));
            animator.SetFloat(MoveSpeedHash, _isMovingBackward ? -speed : Mathf.Max(speed, stepSpeed), moveDampTime, deltaTime);
            animator.SetFloat(MoveXHash, localVelocity.x, moveDampTime, deltaTime);
            animator.SetFloat(MoveZHash, localVelocity.z, moveDampTime, deltaTime);
            animator.SetFloat(ExertionHash, _exertion);
            animator.SetFloat(LookPitchHash, look.Pitch);
            animator.SetBool(IsCrouchingHash, movement.IsCrouching);
            animator.SetBool(IsSeatedHash, seating.IsSeated);
            animator.SetFloat(FeetUpHash, _feetUp);
            animator.SetBool(IsMovingHash, isMoving || stepSpeed > 0f);
        }

        private void OnAnimatorIK(int layerIndex)
        {
            Vector3 lookTarget = _head.position + look.LookRotation * Vector3.forward * LookTargetDistance;
            animator.SetLookAtWeight(lookWeight, lookBodyWeight * (1f - _swivelLock), lookHeadWeight, 0f, lookClampWeight);
            animator.SetLookAtPosition(lookTarget);
        }

        private void LateUpdate()
        {
            ApplyFacing();
            float spineTurn = -_bodyTurn - _yawOffset * Mathf.Lerp(upperBodyFollow, 1f, _upperBodyLock) * (1f - Mathf.Max(_feetUp, _seatFacing, seating.ArmrestGrip));
            if (Mathf.Approximately(_bodyTurn, 0f) && Mathf.Approximately(spineTurn, 0f))
            {
                return;
            }

            Vector3 up = movement.transform.up;
            _hips.rotation = Quaternion.AngleAxis(_bodyTurn, up) * _hips.rotation;
            var counterTurn = Quaternion.AngleAxis(spineTurn / _spineBones.Count, up);
            foreach (var bone in _spineBones)
            {
                bone.rotation = counterTurn * bone.rotation;
            }
        }

        private void ApplyFacing()
        {
            transform.localRotation = Quaternion.AngleAxis(_yawOffset, Vector3.up) * _restLocalRotation;
        }

        private float UpdateFacing(bool isMoving, float deltaTime)
        {
            float rootYaw = movement.transform.eulerAngles.y;
            float stepSpeed = 0f;
            if (seating.IsSeated)
            {
                float seatedYaw = seating.IsBodyFacingSeat ? seating.FacingYaw : rootYaw;
                _bodyYaw = Mathf.SmoothDampAngle(_bodyYaw, seatedYaw, ref _bodyYawVelocity, followSmoothTime, Mathf.Infinity, deltaTime);
                _isTurningInPlace = false;
            }
            else if (isMoving)
            {
                _bodyYaw = Mathf.SmoothDampAngle(_bodyYaw, rootYaw, ref _bodyYawVelocity, followSmoothTime, Mathf.Infinity, deltaTime);
                _isTurningInPlace = false;
            }
            else
            {
                _bodyYawVelocity = 0f;
                _isTurningInPlace |= Mathf.Abs(Mathf.DeltaAngle(rootYaw, _bodyYaw)) > turnThreshold;
                if (_isTurningInPlace)
                {
                    _bodyYaw = Mathf.MoveTowardsAngle(_bodyYaw, rootYaw, turnDegreesPerSecond * deltaTime);
                    _isTurningInPlace = Mathf.Abs(Mathf.DeltaAngle(rootYaw, _bodyYaw)) > turnSettleAngle;
                    stepSpeed = turnStepSpeed;
                }
            }

            _yawOffset = Mathf.DeltaAngle(rootYaw, _bodyYaw);
            if (Mathf.Abs(_yawOffset) > maxBodyLag)
            {
                _yawOffset = Mathf.Sign(_yawOffset) * maxBodyLag;
                _bodyYaw = rootYaw + _yawOffset;
            }

            ApplyFacing();
            return stepSpeed;
        }
    }
}
