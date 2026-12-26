using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [RequireComponent(typeof(CharacterController))]
    public sealed class CharacterMovement : MonoBehaviour
    {
        private const float GroundedVerticalVelocity = -2f;
        private const float CeilingCheckSkin = 0.05f;
        private const float MinHeightGap = 0.1f;

        [SerializeField, Required, FoldoutGroup("References")] private CharacterController characterController;
        [SerializeField, BoxGroup("Movement")] private float walkSpeed = 1.45f;
        [SerializeField, BoxGroup("Movement")] private float sprintSpeed = 3.3f;
        [SerializeField, BoxGroup("Movement"), Range(0.1f, 1f)] private float backwardSpeedMultiplier = 0.75f;
        [SerializeField, BoxGroup("Movement")] private float acceleration = 8f;
        [SerializeField, BoxGroup("Movement")] private float gravity = -20f;
        [SerializeField, BoxGroup("Crouch")] private float crouchSpeed = 1f;
        [SerializeField, BoxGroup("Crouch")] private float standingHeight = 1.75f;
        [SerializeField, BoxGroup("Crouch")] private float crouchingHeight = 1.5f;
        [SerializeField, BoxGroup("Crouch")] private float crouchTransitionSpeed = 6f;
        [SerializeField, BoxGroup("Crouch")] private LayerMask ceilingMask = ~0;

        public bool IsCrouching { get; private set; }
        public Vector3 HorizontalVelocity => _horizontalVelocity;

        private Vector3 _moveDirection;
        private Vector3 _horizontalVelocity;
        private float _verticalVelocity;
        private bool _isSprintRequested;

#if UNITY_EDITOR
        private void OnValidate()
        {
            characterController ??= GetComponent<CharacterController>();
            crouchingHeight = Mathf.Max(crouchingHeight, characterController.radius * 2f);
            standingHeight = Mathf.Max(standingHeight, crouchingHeight + MinHeightGap);
        }
#endif

        public void SetMoveDirection(Vector3 worldDirection)
        {
            worldDirection.y = 0f;
            _moveDirection = Vector3.ClampMagnitude(worldDirection, 1f);
        }

        public void SetSprint(bool isSprinting)
        {
            _isSprintRequested = isSprinting;
        }

        public void ToggleCrouch()
        {
            if (IsCrouching && !CanStandUp())
            {
                return;
            }

            IsCrouching = !IsCrouching;
        }

        private void Awake()
        {
            ApplyHeight(standingHeight);
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            UpdateHeight(deltaTime);
            UpdateHorizontalVelocity(deltaTime);
            UpdateVerticalVelocity(deltaTime);
            characterController.Move((_horizontalVelocity + Vector3.up * _verticalVelocity) * deltaTime);
        }

        private void UpdateHorizontalVelocity(float deltaTime)
        {
            Vector3 targetVelocity = _moveDirection * (GetTargetSpeed() * GetDirectionSpeedMultiplier());
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, acceleration * deltaTime);
        }

        private void UpdateVerticalVelocity(float deltaTime)
        {
            if (characterController.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = GroundedVerticalVelocity;
            }

            _verticalVelocity += gravity * deltaTime;
        }

        private float GetTargetSpeed()
        {
            if (IsCrouching)
            {
                return crouchSpeed;
            }

            return _isSprintRequested ? sprintSpeed : walkSpeed;
        }

        private float GetDirectionSpeedMultiplier()
        {
            if (_moveDirection == Vector3.zero)
            {
                return 1f;
            }

            float backwardAmount = Mathf.Clamp01(-Vector3.Dot(_moveDirection.normalized, transform.forward));
            return Mathf.Lerp(1f, backwardSpeedMultiplier, backwardAmount);
        }

        private void UpdateHeight(float deltaTime)
        {
            float targetHeight = IsCrouching ? crouchingHeight : standingHeight;
            if (Mathf.Approximately(characterController.height, targetHeight))
            {
                return;
            }

            ApplyHeight(Mathf.MoveTowards(characterController.height, targetHeight, crouchTransitionSpeed * deltaTime));
        }

        private void ApplyHeight(float height)
        {
            characterController.height = height;
            characterController.center = new Vector3(0f, height * 0.5f, 0f);
        }

        private bool CanStandUp()
        {
            float radius = characterController.radius;
            Vector3 bottomSphereCenter = transform.position + Vector3.up * (radius + CeilingCheckSkin);
            Vector3 topSphereCenter = transform.position + Vector3.up * (standingHeight - radius);
            int obstacleMask = ceilingMask & ~(1 << gameObject.layer);
            return !Physics.CheckCapsule(bottomSphereCenter, topSphereCenter, radius - CeilingCheckSkin, obstacleMask, QueryTriggerInteraction.Ignore);
        }
    }
}