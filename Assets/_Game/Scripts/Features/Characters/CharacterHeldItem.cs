using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
using NightHotel.Features.Interaction;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters
{
    [DefaultExecutionOrder(100)]
    public sealed class CharacterHeldItem : MonoBehaviour
    {
        private const string LayerName = "HeldItem";
        private const string FingersLayerName = "HeldItemFingers";
        private const AvatarIKGoal ItemHand = AvatarIKGoal.RightHand;

        [SerializeField, Required, FoldoutGroup("References")] private Character character;
        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, Required, FoldoutGroup("References")] private CharacterAnimator characterAnimator;
        [SerializeField, BoxGroup("Motion")] private float raiseDuration = 0.3f;
        [SerializeField, BoxGroup("Motion")] private float lowerDuration = 0.3f;
        [SerializeField, BoxGroup("Motion")] private IKBlendSettings handAttach = new(0.35f, Ease.OutQuad);
        [SerializeField, BoxGroup("Steadiness"), Range(0f, 1f)] private float steadiness = 0.7f;
        [SerializeField, BoxGroup("Steadiness")] private float steadySharpness = 4f;
        [SerializeField, BoxGroup("Steadiness")] private float steadyFadeDuration = 0.2f;
        [SerializeField, BoxGroup("Feet Up")] private Transform feetUpHoldPoint;
        [SerializeField, BoxGroup("Feet Up")] private float feetUpHoldBlendDuration = 0.4f;
        [SerializeField, BoxGroup("Feet Up"), MinMaxSlider(-89f, 89f, true)] private Vector2 feetUpHoldPitchRange = new(-30f, 15f);
        [SerializeField, BoxGroup("Start")] private HoldableItem initialItem;

        public HoldableItem Item { get; private set; }
        public bool IsHolding => Item != null;
        public bool IsUsing { get; private set; }
        public bool IsBusy => IsUsing || (IsHolding && (Item.IsMoving || _isTakingInHand));

        private int _layerIndex;
        private int _fingersLayerIndex;
        private bool _isTakingInHand;
        private CancellationTokenSource _handLifetime;
        private HandSteadiness _steadiness;
        private float _feetUpHoldWeight;

#if UNITY_EDITOR
        private void OnValidate()
        {
            character ??= GetComponentInParent<Character>();
            animator ??= character ? character.GetComponentInChildren<Animator>() : null;
            characterAnimator ??= character ? character.GetComponentInChildren<CharacterAnimator>() : null;
            raiseDuration = Mathf.Max(0.01f, raiseDuration);
            steadySharpness = Mathf.Max(0.01f, steadySharpness);
            steadyFadeDuration = Mathf.Max(0.01f, steadyFadeDuration);
            lowerDuration = Mathf.Max(0.01f, lowerDuration);
            feetUpHoldBlendDuration = Mathf.Max(0.01f, feetUpHoldBlendDuration);
        }
#endif

        public void Hold(HoldableItem item)
        {
            Debug.Assert(item != null, "Held item is missing.", this);
            Debug.Assert(!IsHolding, "Character already holds an item.", this);
            Item = item;
            if (item.HandGrip)
            {
                TakeInHandAsync(item).Forget();
            }
            else
            {
                item.MoveToAsync(transform).Forget();
            }
        }

        public HoldableItem Release()
        {
            Debug.Assert(!IsUsing, "Held item is released while it is being used.", this);
            var item = Item;
            Item = null;
            if (item && item.HandGrip)
            {
                LowerHandAsync().Forget();
            }

            return item;
        }

        public void ReturnToRest()
        {
            if (IsHolding && !IsBusy)
            {
                ReturnToRestAfterPoseAsync(destroyCancellationToken).Forget();
            }
        }

        public bool TryUse(Character user)
        {
            if (!IsHolding || IsBusy || !Item.TryGetComponent(out IUsableItem usableItem) || !usableItem.CanUse)
            {
                return false;
            }

            UseAsync(usableItem, user, destroyCancellationToken).Forget();
            return true;
        }

        public void UseHeldItem()
        {
            TryUse(character);
        }

        public async UniTask PlayHandStateAsync(string stateName, CancellationToken cancellationToken)
        {
            Debug.Assert(IsHolding && Item.HandGrip, "Hand states need an item held in the hand.", this);
            int stateHash = Animator.StringToHash(stateName);
            Debug.Assert(animator.HasState(_layerIndex, stateHash), $"The {LayerName} layer has no {stateName} state.", this);
            using var lifetime = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, _handLifetime.Token);
            animator.Play(stateHash, _layerIndex, 0f);
            await UniTask.WaitUntil(() => IsInState(stateHash), cancellationToken: lifetime.Token);
            await UniTask.WaitUntil(() => !IsInState(stateHash) || animator.GetCurrentAnimatorStateInfo(_layerIndex).normalizedTime >= 1f, cancellationToken: lifetime.Token);
            if (IsHolding)
            {
                animator.Play(Animator.StringToHash(Item.HandHoldState), _layerIndex, 0f);
            }
        }

        private void Awake()
        {
            _layerIndex = animator.GetLayerIndex(LayerName);
            _fingersLayerIndex = animator.GetLayerIndex(FingersLayerName);
            Debug.Assert(_layerIndex >= 0, $"Animator has no {LayerName} layer.", this);
            Debug.Assert(_fingersLayerIndex >= 0, $"Animator has no {FingersLayerName} layer.", this);
            animator.SetLayerWeight(_layerIndex, 0f);
            animator.SetLayerWeight(_fingersLayerIndex, 0f);
        }

        private void Start()
        {
            var hand = character.IK.GetFrame(ItemHand);
            Debug.Assert(hand != null, $"{name}: the item hand has no frame.", this);
            _steadiness = new HandSteadiness(character.Look.CameraTarget, hand);
            if (initialItem)
            {
                Hold(initialItem);
            }
        }

        private void LateUpdate()
        {
            if (character.IK.IsDriving(ItemHand))
            {
                _steadiness.Reset();
                return;
            }

            bool isItemInHand = IsHolding && Item.HandGrip && !_isTakingInHand && !IsUsing;
            bool isFullyRaised = Mathf.Approximately(animator.GetLayerWeight(_layerIndex), 1f);
            bool isHeldAtFeetUpPoint = isItemInHand && isFullyRaised && feetUpHoldPoint && character.Seating.IsFeetUp;
            _feetUpHoldWeight = Mathf.MoveTowards(_feetUpHoldWeight, isHeldAtFeetUpPoint ? 1f : 0f, Time.deltaTime / feetUpHoldBlendDuration);
            if (_feetUpHoldWeight > 0f)
            {
                _steadiness.Reset();
                HoldAtFeetUpPoint();
                return;
            }

            _steadiness.Apply(isItemInHand && isFullyRaised, steadiness, steadySharpness, steadyFadeDuration, Time.deltaTime);
        }

        private void OnDisable()
        {
            _feetUpHoldWeight = 0f;
            _steadiness.Reset();
        }

        private void OnDestroy()
        {
            CancelHand();
        }

        private void HoldAtFeetUpPoint()
        {
            var hand = character.IK.GetFrame(ItemHand);
            var view = character.Look.CameraTarget;
            float pitch = Mathf.Clamp(character.Look.Pitch, feetUpHoldPitchRange.x, feetUpHoldPitchRange.y);
            var holdRotation = view.parent.rotation * Quaternion.Euler(pitch, 0f, 0f);
            Vector3 holdPosition = view.position + holdRotation * feetUpHoldPoint.localPosition;
            var goal = new IKGoal
            {
                Position = Vector3.Lerp(hand.AnchorPosition, holdPosition, _feetUpHoldWeight),
                Rotation = Quaternion.Slerp(hand.AnchorRotation, holdRotation * feetUpHoldPoint.localRotation, _feetUpHoldWeight),
                Hint = hand.MiddleBone.position,
                Weight = 1f,
                RotationWeight = 1f,
            };
            IKLimbSolver.Solve(hand, goal, null, null, IKAnchor.Palm);
        }

        private async UniTaskVoid TakeInHandAsync(HoldableItem item)
        {
            int holdStateHash = Animator.StringToHash(item.HandHoldState);
            Debug.Assert(animator.HasState(_layerIndex, holdStateHash), $"The {LayerName} layer has no {item.HandHoldState} state.", item);
            Debug.Assert(animator.HasState(_fingersLayerIndex, holdStateHash), $"The {FingersLayerName} layer has no {item.HandHoldState} state.", item);
            var hand = character.IK.GetFrame(ItemHand);
            Debug.Assert(hand != null && hand.HasFingers, $"{name}: the item hand has no frame.", this);

            CancelHand();
            _handLifetime = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            var cancellationToken = _handLifetime.Token;
            item.LeaveRest();
            characterAnimator.IsUpperBodyLocked = true;
            animator.Play(holdStateHash, _layerIndex, 0f);
            animator.Play(holdStateHash, _fingersLayerIndex, 0f);
            _isTakingInHand = true;
            try
            {
                await UniTask.WhenAll(
                    FadeLayerAsync(1f, raiseDuration, cancellationToken),
                    HandAttachment.AttachAsync(hand, item.HandGrip, item.transform, handAttach, cancellationToken));
            }
            finally
            {
                _isTakingInHand = false;
            }
        }

        private async UniTaskVoid ReturnToRestAfterPoseAsync(CancellationToken cancellationToken)
        {
            await UniTask.Yield(PlayerLoopTiming.PostLateUpdate, cancellationToken);
            if (IsHolding && !IsBusy)
            {
                await Release().ReturnToRestAsync();
            }
        }

        private async UniTaskVoid LowerHandAsync()
        {
            CancelHand();
            characterAnimator.IsUpperBodyLocked = false;
            _handLifetime = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            await FadeLayerAsync(0f, lowerDuration, _handLifetime.Token);
        }

        private void CancelHand()
        {
            if (_handLifetime == null)
            {
                return;
            }

            _handLifetime.Cancel();
            _handLifetime.Dispose();
            _handLifetime = null;
        }

        private bool IsInState(int stateHash)
        {
            return animator.GetCurrentAnimatorStateInfo(_layerIndex).shortNameHash == stateHash;
        }

        private async UniTask FadeLayerAsync(float targetWeight, float duration, CancellationToken cancellationToken)
        {
            float weight = animator.GetLayerWeight(_layerIndex);
            while (!Mathf.Approximately(weight, targetWeight))
            {
                weight = Mathf.MoveTowards(weight, targetWeight, Time.deltaTime / duration);
                animator.SetLayerWeight(_layerIndex, weight);
                animator.SetLayerWeight(_fingersLayerIndex, weight);
                await UniTask.Yield(PlayerLoopTiming.Update, cancellationToken);
            }
        }

        private async UniTaskVoid UseAsync(IUsableItem usableItem, Character user, CancellationToken cancellationToken)
        {
            IsUsing = true;
            try
            {
                await usableItem.UseAsync(user, cancellationToken);
            }
            finally
            {
                IsUsing = false;
            }
        }
    }
}
