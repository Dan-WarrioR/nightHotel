using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
using NightHotel.Features.Items;
using NightHotel.GameData.Items;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(100)]
    public sealed class CharacterFlashlight : MonoBehaviour
    {
        private const string LayerName = "Phone";
        private const AvatarIKGoal PhoneHand = AvatarIKGoal.LeftHand;
        private static readonly int HoldState = Animator.StringToHash("Hold");
        private static readonly int PressState = Animator.StringToHash("Press");

        [SerializeField, Required, FoldoutGroup("References")] private Character character;
        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, Required, FoldoutGroup("References")] private Flashlight device;
        [SerializeField, Required] private Item requiredItem;
        [SerializeField, BoxGroup("Motion")] private float raiseDuration = 0.35f;
        [SerializeField, BoxGroup("Motion")] private float lowerDuration = 0.3f;
        [SerializeField, BoxGroup("Motion"), Range(0f, 1f)] private float switchMoment = 0.35f;
        [SerializeField, BoxGroup("Beam")] private float aimDistance = 4f;
        [SerializeField, BoxGroup("Beam")] private float aimSharpness = 12f;
        [SerializeField, BoxGroup("Steadiness"), Range(0f, 1f)] private float steadiness = 0.7f;
        [SerializeField, BoxGroup("Steadiness")] private float steadySharpness = 4f;
        [SerializeField, BoxGroup("Steadiness")] private float steadyFadeDuration = 0.2f;

        public bool IsOn => _isWanted;

        private bool _isWanted;
        private bool _isRaised;
        private int _layerIndex;
        private bool _isAiming;
        private Vector3 _aimDirection;
        private float _steadyWeight;
        private Vector3 _steadyLocalPosition;
        private Quaternion _steadyLocalRotation;

#if UNITY_EDITOR
        private void OnValidate()
        {
            character ??= GetComponentInParent<Character>();
            animator ??= GetComponentInChildren<Animator>();
            raiseDuration = Mathf.Max(0.01f, raiseDuration);
            lowerDuration = Mathf.Max(0.01f, lowerDuration);
            aimDistance = Mathf.Max(0.1f, aimDistance);
            aimSharpness = Mathf.Max(0.01f, aimSharpness);
            steadySharpness = Mathf.Max(0.01f, steadySharpness);
            steadyFadeDuration = Mathf.Max(0.01f, steadyFadeDuration);
        }
#endif

        public void Toggle()
        {
            SetOn(!_isWanted);
        }

        public void SetOn(bool isOn)
        {
            _isWanted = isOn && character.Inventory.Has(requiredItem);
        }

        private void Awake()
        {
            _layerIndex = animator.GetLayerIndex(LayerName);
            Debug.Assert(_layerIndex >= 0, $"Animator has no {LayerName} layer.", this);
            animator.SetLayerWeight(_layerIndex, 0f);
        }

        private void Start()
        {
            var hand = character.IK.GetFrame(PhoneHand);
            Debug.Assert(hand != null && hand.HasFingers, $"{name}: the phone hand has no IK frame.", this);
            HandAttachment.Attach(hand, device.GripPoint, device.transform);
            device.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (_isWanted && !character.Inventory.Has(requiredItem))
            {
                _isWanted = false;
            }

            if (_isWanted && !_isRaised && !IsHandBusy())
            {
                HoldAsync(destroyCancellationToken).Forget();
            }
        }

        private void LateUpdate()
        {
            SteadyHand();
            if (!device.IsOn)
            {
                _isAiming = false;
                return;
            }

            var view = character.Look.CameraTarget;
            Vector3 viewDirection = view.forward;
            _aimDirection = _isAiming
                ? Vector3.Slerp(_aimDirection, viewDirection, 1f - Mathf.Exp(-aimSharpness * Time.deltaTime))
                : viewDirection;
            _isAiming = true;
            device.AimAt(view.position + _aimDirection * aimDistance);
        }

        private void SteadyHand()
        {
            if (IsHandBusy())
            {
                _steadyWeight = 0f;
                return;
            }

            bool isFullyRaised = Mathf.Approximately(animator.GetLayerWeight(_layerIndex), 1f);
            float previousWeight = _steadyWeight;
            _steadyWeight = Mathf.MoveTowards(_steadyWeight, isFullyRaised ? steadiness : 0f, Time.deltaTime / steadyFadeDuration);
            if (_steadyWeight <= 0f)
            {
                return;
            }

            var view = character.Look.CameraTarget;
            var hand = character.IK.GetFrame(PhoneHand);
            Vector3 handPosition = hand.AnchorPosition;
            Quaternion handRotation = hand.AnchorRotation;
            Vector3 localPosition = view.InverseTransformPoint(handPosition);
            Quaternion localRotation = Quaternion.Inverse(view.rotation) * handRotation;
            if (previousWeight <= 0f)
            {
                _steadyLocalPosition = localPosition;
                _steadyLocalRotation = localRotation;
            }
            else
            {
                float blend = 1f - Mathf.Exp(-steadySharpness * Time.deltaTime);
                _steadyLocalPosition = Vector3.Lerp(_steadyLocalPosition, localPosition, blend);
                _steadyLocalRotation = Quaternion.Slerp(_steadyLocalRotation, localRotation, blend);
            }

            float weight = _steadyWeight;

            var goal = new IKGoal
            {
                Position = Vector3.Lerp(handPosition, view.TransformPoint(_steadyLocalPosition), weight),
                Rotation = Quaternion.Slerp(handRotation, view.rotation * _steadyLocalRotation, weight),
                Hint = hand.MiddleBone.position,
                Weight = 1f,
                RotationWeight = 1f,
            };
            IKLimbSolver.Solve(hand, goal, null, null);
        }

        private async UniTaskVoid HoldAsync(CancellationToken cancellationToken)
        {
            _isRaised = true;
            device.gameObject.SetActive(true);
            animator.Play(HoldState, _layerIndex, 0f);
            try
            {
                await FadeAsync(1f, raiseDuration, cancellationToken);
                if (!IsHandBusy())
                {
                    await PressAsync(true, cancellationToken);
                    await UniTask.WaitUntil(() => !_isWanted || IsHandBusy(), cancellationToken: cancellationToken);
                }

                if (IsHandBusy())
                {
                    device.SetOn(false);
                    animator.SetLayerWeight(_layerIndex, 0f);
                    return;
                }

                await PressAsync(false, cancellationToken);
                await FadeAsync(0f, lowerDuration, cancellationToken);
            }
            finally
            {
                if (device)
                {
                    device.SetOn(false);
                    device.gameObject.SetActive(false);
                }

                if (animator)
                {
                    animator.SetLayerWeight(_layerIndex, 0f);
                }

                _isRaised = false;
            }
        }

        private async UniTask PressAsync(bool isOn, CancellationToken cancellationToken)
        {
            animator.Play(PressState, _layerIndex, 0f);
            await UniTask.WaitUntil(() => IsInState(PressState), cancellationToken: cancellationToken);
            await UniTask.WaitUntil(() => !IsInState(PressState) || animator.GetCurrentAnimatorStateInfo(_layerIndex).normalizedTime >= switchMoment, cancellationToken: cancellationToken);
            device.SetOn(isOn);
            await UniTask.WaitUntil(() => IsInState(HoldState), cancellationToken: cancellationToken);
        }

        private bool IsInState(int stateHash)
        {
            return animator.GetCurrentAnimatorStateInfo(_layerIndex).shortNameHash == stateHash;
        }

        private bool IsHandBusy()
        {
            return character.IK.IsDriving(PhoneHand);
        }

        private async UniTask FadeAsync(float targetWeight, float duration, CancellationToken cancellationToken)
        {
            float weight = animator.GetLayerWeight(_layerIndex);
            while (!Mathf.Approximately(weight, targetWeight))
            {
                weight = Mathf.MoveTowards(weight, targetWeight, Time.deltaTime / duration);
                animator.SetLayerWeight(_layerIndex, weight);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
        }
    }
}
