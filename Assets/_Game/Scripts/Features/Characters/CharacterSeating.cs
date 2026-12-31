using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
using NightHotel.Features.Seating;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(60)]
    [RequireComponent(typeof(CharacterMovement), typeof(CharacterLook), typeof(CharacterController))]
    public sealed class CharacterSeating : MonoBehaviour
    {
        private const AvatarIKGoal LeftHand = AvatarIKGoal.LeftHand;
        private const AvatarIKGoal RightHand = AvatarIKGoal.RightHand;
        private const float LeftSide = -1f;
        private const float RightSide = 1f;

        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterController characterController;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterAnimator body;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterIK ik;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterHeldItem heldItem;
        [SerializeField, BoxGroup("Seat")] private Seat initialSeat;
        [SerializeField, BoxGroup("Seat")] private bool startWithFeetUp;
        [SerializeField, BoxGroup("Seat"), Range(0f, 90f)] private float relaxedSwivelYawOffset = 25f;
        [SerializeField, BoxGroup("Armrests")] private float armrestBlendDuration = 0.4f;
        [SerializeField, BoxGroup("Armrests")] private Vector3 armrestElbowOffset = new(0.10f, -0.22f, -0.08f);

        public bool IsSeated => _seat;
        public bool IsFeetUp { get; private set; }
        public bool IsSwivelLocked => _isSwivelLocked;
        public bool IsBodyFacingSeat => IsFeetUp || _isSwivelLocked;
        public float ArmrestGrip => Mathf.Max(_leftArmrestWeight, _rightArmrestWeight);

        public float FacingYaw
        {
            get
            {
                Debug.Assert(IsSeated, "Character is not seated.", this);
                return _seat.FacingYaw;
            }
        }

        private Seat _seat;
        private bool _isSwivelLocked;
        private float _swivelYawOffset;
        private bool _isArmrestGripEnabled = true;
        private float _leftArmrestWeight;
        private float _rightArmrestWeight;

#if UNITY_EDITOR
        private void OnValidate()
        {
            movement ??= GetComponent<CharacterMovement>();
            look ??= GetComponent<CharacterLook>();
            characterController ??= GetComponent<CharacterController>();
            body ??= GetComponentInChildren<CharacterAnimator>(true);
            ik ??= GetComponentInChildren<CharacterIK>(true);
            heldItem ??= GetComponentInChildren<CharacterHeldItem>(true);
            armrestBlendDuration = Mathf.Max(0.01f, armrestBlendDuration);
        }
#endif

        public void Sit(Seat seat)
        {
            Debug.Assert(seat, "Seat is missing.", this);
            Debug.Assert(!IsSeated, "Character is already seated.", this);
            movement.enabled = false;
            characterController.enabled = false;
            transform.SetPositionAndRotation(seat.transform.position, Quaternion.Euler(0f, seat.FacingYaw, 0f));
            look.FaceWithYawLimit(seat.FacingYaw, seat.MaxYawOffset);
            seat.Occupy(body.transform);
            _seat = seat;
        }

        public void PutFeetUp()
        {
            Debug.Assert(IsSeated, "Feet go up only while seated.", this);
            if (IsFeetUp)
            {
                return;
            }

            IsFeetUp = true;
            look.LimitYaw(_seat.FeetUpLookCenterYaw, _seat.FeetUpMaxYawOffset);
            look.SetBasePitchLimits(_seat.FeetUpMaxLookUp, _seat.FeetUpMaxLookDown);
        }

        public void TakeFeetDown()
        {
            Debug.Assert(IsSeated, "Feet go down only while seated.", this);
            if (!IsFeetUp)
            {
                return;
            }

            IsFeetUp = false;
            look.LimitYaw(_seat.FacingYaw, _isSwivelLocked ? _swivelYawOffset : _seat.MaxYawOffset);
            look.ResetBasePitchLimits();
        }

        public void LockSwivel()
        {
            Debug.Assert(IsSeated, "Only a seated character can lock the swivel.", this);
            _isSwivelLocked = true;
            look.TurnToYaw(_seat.FacingYaw);
            _swivelYawOffset = 0f;
            look.LimitYaw(_seat.FacingYaw, _swivelYawOffset);
        }

        public void RelaxSwivel()
        {
            Debug.Assert(IsSeated, "Only a seated character can relax the swivel lock.", this);
            if (!_isSwivelLocked)
            {
                return;
            }

            _swivelYawOffset = relaxedSwivelYawOffset;
            if (!IsFeetUp)
            {
                look.LimitYaw(_seat.FacingYaw, _swivelYawOffset);
            }
        }

        public void UnlockSwivel()
        {
            Debug.Assert(IsSeated, "Only a seated character can swivel freely.", this);
            _isSwivelLocked = false;
            if (IsFeetUp)
            {
                look.LimitYaw(_seat.FeetUpLookCenterYaw, _seat.FeetUpMaxYawOffset);
                return;
            }

            look.ReleaseYawLimit();
        }

        public void SetArmrestGrip(bool isEnabled)
        {
            _isArmrestGripEnabled = isEnabled;
        }

        private void Start()
        {
            if (!initialSeat)
            {
                return;
            }

            Sit(initialSeat);
            if (startWithFeetUp)
            {
                PutFeetUp();
            }
        }

        private void LateUpdate()
        {
            if (!IsSeated)
            {
                _leftArmrestWeight = 0f;
                _rightArmrestWeight = 0f;
                return;
            }

            float step = Time.deltaTime / armrestBlendDuration;
            var torso = GetTorsoRotation();
            _leftArmrestWeight = GripArmrest(LeftHand, _seat.LeftArmrest, _leftArmrestWeight, step, false, torso, LeftSide);
            _rightArmrestWeight = GripArmrest(RightHand, _seat.RightArmrest, _rightArmrestWeight, step, heldItem.IsHolding, torso, RightSide);
        }

        private Quaternion GetTorsoRotation()
        {
            Vector3 shoulderLine = ik.GetFrame(RightHand).RootBone.position - ik.GetFrame(LeftHand).RootBone.position;
            Vector3 forward = Vector3.Cross(shoulderLine, Vector3.up);
            return forward.sqrMagnitude > 0f ? Quaternion.LookRotation(forward, Vector3.up) : body.transform.rotation;
        }

        private float GripArmrest(AvatarIKGoal limb, Transform armrest, float weight, float step, bool isHandBusy, Quaternion torso, float side)
        {
            if (!armrest || ik.IsDriving(limb))
            {
                return 0f;
            }

            bool shouldGrip = _isArmrestGripEnabled && !isHandBusy;
            weight = Mathf.MoveTowards(weight, shouldGrip ? 1f : 0f, step);
            if (weight <= 0f)
            {
                return weight;
            }

            var hand = ik.GetFrame(limb);
            var goal = new IKGoal
            {
                Position = armrest.position,
                Rotation = armrest.rotation,
                Hint = hand.RootBone.position + torso * new Vector3(side * armrestElbowOffset.x, armrestElbowOffset.y, armrestElbowOffset.z),
                Weight = Mathf.SmoothStep(0f, 1f, weight),
                RotationWeight = Mathf.SmoothStep(0f, 1f, weight),
            };
            IKLimbSolver.Solve(hand, goal, null, null, IKAnchor.Palm);
            return weight;
        }
    }
}
