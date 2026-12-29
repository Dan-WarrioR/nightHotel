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
        private const AvatarIKGoal PinnedHand = AvatarIKGoal.LeftHand;
        private const float PinCaptureBlend = 0.99f;

        [SerializeField, Required, FoldoutGroup("References")] private CharacterMovement movement;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterLook look;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterController characterController;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterAnimator body;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterIK ik;
        [SerializeField, BoxGroup("Seat")] private Seat initialSeat;
        [SerializeField, BoxGroup("Seat")] private bool startWithFeetUp;

        public bool IsSeated => _seat;
        public bool IsFeetUp { get; private set; }

        public float FacingYaw
        {
            get
            {
                Debug.Assert(IsSeated, "Character is not seated.", this);
                return _seat.FacingYaw;
            }
        }

        private Seat _seat;
        private bool _isHandPinned;
        private IKTarget _handPin;

#if UNITY_EDITOR
        private void OnValidate()
        {
            movement ??= GetComponent<CharacterMovement>();
            look ??= GetComponent<CharacterLook>();
            characterController ??= GetComponent<CharacterController>();
            body ??= GetComponentInChildren<CharacterAnimator>(true);
            ik ??= GetComponentInChildren<CharacterIK>(true);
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
            _isHandPinned = false;
            look.LimitYaw(_seat.FacingYaw, _seat.MaxYawOffset);
            look.ResetBasePitchLimits();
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
            if (!IsFeetUp || ik.IsDriving(PinnedHand))
            {
                return;
            }

            var hand = ik.GetFrame(PinnedHand);
            if (!_isHandPinned)
            {
                if (body.FeetUpBlend < PinCaptureBlend)
                {
                    return;
                }

                _handPin = IKTarget.InSpace(_seat.transform, _seat.transform.InverseTransformPoint(hand.AnchorPosition), Quaternion.Inverse(_seat.transform.rotation) * hand.AnchorRotation);
                _isHandPinned = true;
            }

            var goal = new IKGoal
            {
                Position = _handPin.Position,
                Rotation = _handPin.Rotation,
                Hint = hand.MiddleBone.position,
                Weight = 1f,
                RotationWeight = 1f,
            };
            IKLimbSolver.Solve(hand, goal, null, null, IKAnchor.Palm);
        }
    }
}
