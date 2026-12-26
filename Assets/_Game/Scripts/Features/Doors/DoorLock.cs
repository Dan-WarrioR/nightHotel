using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;
using NightHotel.Features.Interaction;
using NightHotel.GameData.Items;
using NightHotel.GameData.Tags;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Doors
{
    [RequireComponent(typeof(DoorSwing))]
    public sealed class DoorLock : MonoBehaviour, IInteractable
    {
        private const int HandEntryIndex = 0;
        private const float Withdrawn = 0f;
        private const float Inserted = 1f;
        private const float Unturned = 0f;
        private const float HoldFacingMargin = 15f;
        private const float MaxFacingAngle = 180f;

        [SerializeField, Required] private Item key;
        [SerializeField, Required, FoldoutGroup("References")] private DoorSwing swing;
        [SerializeField, Required, FoldoutGroup("References")] private GameTagEventBusAsset eventBus;
        [SerializeField, Required, FoldoutGroup("References")] private Transform hinge;
        [SerializeField, Required, FoldoutGroup("References")] private Transform leaf;
        [SerializeField, Required, FoldoutGroup("References")] private IKPose frontHandlePose;
        [SerializeField, Required, FoldoutGroup("References")] private IKPose backHandlePose;
        [SerializeField, Required, FoldoutGroup("References")] private IKPose frontKeyPose;
        [SerializeField, Required, FoldoutGroup("References")] private IKPose backKeyPose;
        [SerializeField, Required, FoldoutGroup("References")] private Transform frontKeyhole;
        [SerializeField, Required, FoldoutGroup("References")] private Transform backKeyhole;
        [SerializeField, Required, FoldoutGroup("References")] private Transform keyModel;
        [SerializeField, Required, FoldoutGroup("References")] private Transform keyRightGripPoint;
        [SerializeField, Required, FoldoutGroup("References")] private Transform keyLeftGripPoint;
        [SerializeField, Required, FoldoutGroup("References")] private Transform keyTip;
        [SerializeField, BoxGroup("Hand")] private IKBlendSettings grip = new(0.15f, Ease.OutQuad);
        [SerializeField, BoxGroup("Hand"), Range(0.5f, 1f)] private float maxArmExtension = 1f;
        [SerializeField, BoxGroup("Hand"), Range(0f, 90f)] private float maxFacingAngle = 70f;
        [SerializeField, BoxGroup("Rattle")] private float rattleAngle = 1.5f;
        [SerializeField, BoxGroup("Rattle")] private float rattleDuration = 0.6f;
        [SerializeField, BoxGroup("Rattle")] private float rattleFrequency = 14f;
        [SerializeField, BoxGroup("Key")] private float approachDistance = 0.06f;
        [SerializeField, BoxGroup("Key")] private float insertDepth = 0.025f;
        [SerializeField, BoxGroup("Key")] private IKBlendSettings insert = new(0.35f, Ease.OutQuad);
        [SerializeField, BoxGroup("Key"), Range(-180f, 180f)] private float rightHandTurnAngle = 90f;
        [SerializeField, BoxGroup("Key")] private IKBlendSettings turn = new(0.4f, Ease.InOutQuad);

        public bool CanInteract => swing.IsLocked && !_isBusy;

        private bool _isBusy;
        private bool _isLockPending;
        private Tween _keyTween;
        private Transform _keyRestParent;
        private Vector3 _keyRestPosition;
        private Quaternion _keyRestRotation;
        private Vector3 _keyTipLocalPosition;
        private Quaternion _keyTipLocalRotation;

#if UNITY_EDITOR
        private void OnValidate()
        {
            swing ??= GetComponent<DoorSwing>();
        }
#endif

        public bool CanInteractWith(Character interactor)
        {
            if (!CanInteract)
            {
                return false;
            }

            SelectPose(interactor, out var pose, out var keyhole, out bool hasKey);
            var hand = interactor.IK.GetFrame(pose.Entries[HandEntryIndex].Limb);
            return hand != null && IsPoseReachable(interactor, hand, pose, keyhole, hasKey, false);
        }

        public bool Interact(Character interactor)
        {
            SelectPose(interactor, out var pose, out var keyhole, out bool hasKey);
            var entry = pose.Entries[HandEntryIndex];
            var hand = interactor.IK.GetFrame(entry.Limb);
            if (hand == null || !IsPoseReachable(interactor, hand, pose, keyhole, hasKey, false))
            {
                return false;
            }

            if (hasKey)
            {
                PlaceKeyTarget(entry.Target, keyhole, GetKeyGripPoint(entry.Limb), Withdrawn, Unturned);
            }

            if (!interactor.IK.TryPlay(pose, IKPriority.Interaction, out var handle))
            {
                return false;
            }

            _isBusy = true;
            if (hasKey)
            {
                UnlockAsync(interactor, hand, handle, keyhole, destroyCancellationToken).Forget();
            }
            else
            {
                RattleAsync(interactor, hand, handle, destroyCancellationToken).Forget();
            }

            return true;
        }

        public void Lock()
        {
            if (swing.IsLocked || _isBusy || _isLockPending)
            {
                return;
            }

            LockWhenClosedAsync(destroyCancellationToken).Forget();
        }

        private void Awake()
        {
            foreach (var pose in new[] { frontHandlePose, backHandlePose, frontKeyPose, backKeyPose })
            {
                Debug.Assert(pose.Entries.Count == 1, $"{name}: lock pose {pose.name} must drive exactly one hand.", this);
            }

            Debug.Assert(keyRightGripPoint.IsChildOf(keyModel) && keyLeftGripPoint.IsChildOf(keyModel) && keyTip.IsChildOf(keyModel), $"{name}: key grip points and tip must belong to the key model.", this);
            _keyRestParent = keyModel.parent;
            keyModel.GetLocalPositionAndRotation(out _keyRestPosition, out _keyRestRotation);
            _keyTipLocalPosition = keyModel.InverseTransformPoint(keyTip.position);
            _keyTipLocalRotation = Quaternion.Inverse(keyModel.rotation) * keyTip.rotation;
            keyModel.gameObject.SetActive(false);
            swing.IsLocked = true;
        }

        private void SelectPose(Character interactor, out IKPose pose, out Transform keyhole, out bool hasKey)
        {
            bool isFront = Vector3.Dot(interactor.transform.position - leaf.position, leaf.forward) >= 0f;
            hasKey = interactor.Inventory.Has(key);
            pose = hasKey ? (isFront ? frontKeyPose : backKeyPose) : (isFront ? frontHandlePose : backHandlePose);
            keyhole = isFront ? frontKeyhole : backKeyhole;
        }

        private async UniTaskVoid LockWhenClosedAsync(CancellationToken cancellationToken)
        {
            _isLockPending = true;
            try
            {
                await UniTask.WaitUntil(() => swing.IsClosed, cancellationToken: cancellationToken);
                swing.IsLocked = true;
            }
            finally
            {
                _isLockPending = false;
            }
        }

        private async UniTaskVoid RattleAsync(Character interactor, LimbFrame hand, IKPoseHandle handle, CancellationToken cancellationToken)
        {
            Quaternion closedRotation = hinge.localRotation;
            Tween rattle = default;
            using var reach = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            WatchReachAsync(interactor, hand, handle, null, false, reach).Forget();
            try
            {
                await handle.BlendInAsync(reach.Token);
                await handle.GripAsync(1f, grip, reach.Token);
                eventBus.Raise(GameTag.Door_Locked);
                rattle = Tween.ShakeLocalRotation(hinge, Vector3.up * rattleAngle, rattleDuration, rattleFrequency);
                await rattle.ToUniTask().AttachExternalCancellation(reach.Token).AttachExternalCancellation(handle.Token);
                await handle.GripAsync(0f, grip, reach.Token);
                await handle.BlendOutAsync(reach.Token);
            }
            catch (OperationCanceledException) when (!handle.IsReleased && !cancellationToken.IsCancellationRequested)
            {
                rattle.Stop();
                hinge.localRotation = closedRotation;
                await handle.BlendOutAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (handle.IsReleased && !cancellationToken.IsCancellationRequested)
            {
            }
            finally
            {
                reach.Cancel();
                rattle.Stop();
                if (hinge)
                {
                    hinge.localRotation = closedRotation;
                }

                handle.Release();
                _isBusy = false;
            }
        }

        private async UniTaskVoid UnlockAsync(Character interactor, LimbFrame hand, IKPoseHandle handle, Transform keyhole, CancellationToken cancellationToken)
        {
            var entry = handle.Pose.Entries[HandEntryIndex];
            var handTarget = entry.Target;
            float turnAngle = GetTurnAngle(entry.Limb);
            handTarget.GetLocalPositionAndRotation(out Vector3 targetRestPosition, out Quaternion targetRestRotation);
            keyModel.gameObject.SetActive(true);
            HandAttachment.Attach(hand, GetKeyGripPoint(entry.Limb), keyModel);
            using var reach = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            WatchReachAsync(interactor, hand, handle, keyhole, true, reach).Forget();
            try
            {
                await handle.BlendInAsync(reach.Token);
                await handle.GripAsync(1f, grip, reach.Token);
                await MoveKeyAsync(handle, keyhole, Withdrawn, Inserted, Unturned, Unturned, insert, reach.Token);
                await MoveKeyAsync(handle, keyhole, Inserted, Inserted, Unturned, turnAngle, turn, reach.Token);
                swing.IsLocked = false;
                eventBus.Raise(GameTag.Door_Unlocked);
                await MoveKeyAsync(handle, keyhole, Inserted, Inserted, turnAngle, Unturned, turn, reach.Token);
                await MoveKeyAsync(handle, keyhole, Inserted, Withdrawn, Unturned, Unturned, insert, reach.Token);
                await handle.BlendOutAsync(reach.Token);
            }
            catch (OperationCanceledException) when (!handle.IsReleased && !cancellationToken.IsCancellationRequested)
            {
                _keyTween.Stop();
                await handle.BlendOutAsync(cancellationToken);
            }
            catch (OperationCanceledException) when (handle.IsReleased && !cancellationToken.IsCancellationRequested)
            {
            }
            finally
            {
                reach.Cancel();
                _keyTween.Stop();
                handle.Release();
                if (handTarget)
                {
                    handTarget.SetLocalPositionAndRotation(targetRestPosition, targetRestRotation);
                }

                if (keyModel && cancellationToken.IsCancellationRequested)
                {
                    Destroy(keyModel.gameObject);
                }
                else if (keyModel)
                {
                    keyModel.SetParent(_keyRestParent, false);
                    keyModel.SetLocalPositionAndRotation(_keyRestPosition, _keyRestRotation);
                    keyModel.gameObject.SetActive(false);
                }

                _isBusy = false;
            }
        }

        private async UniTaskVoid WatchReachAsync(Character interactor, LimbFrame hand, IKPoseHandle handle, Transform keyhole, bool hasKey, CancellationTokenSource reach)
        {
            bool isStopped = await UniTask.WaitUntil(() => !interactor || !IsPoseReachable(interactor, hand, handle.Pose, keyhole, hasKey, true), cancellationToken: reach.Token).SuppressCancellationThrow();
            if (!isStopped)
            {
                reach.Cancel();
            }
        }

        private bool IsPoseReachable(Character interactor, LimbFrame hand, IKPose pose, Transform keyhole, bool hasKey, bool isHolding)
        {
            var entry = pose.Entries[HandEntryIndex];
            if (!hasKey)
            {
                return IsWithinReach(interactor, hand, pose, entry.Target.position, isHolding);
            }

            var gripPoint = GetKeyGripPoint(entry.Limb);
            float turnAngle = GetTurnAngle(entry.Limb);
            return IsWithinReach(interactor, hand, pose, GetKeyTargetPose(keyhole, gripPoint, Withdrawn, Unturned).position, isHolding)
                && IsWithinReach(interactor, hand, pose, GetKeyTargetPose(keyhole, gripPoint, Inserted, Unturned).position, isHolding)
                && IsWithinReach(interactor, hand, pose, GetKeyTargetPose(keyhole, gripPoint, Inserted, turnAngle).position, isHolding);
        }

        private bool IsWithinReach(Character interactor, LimbFrame hand, IKPose pose, Vector3 targetPosition, bool isHolding)
        {
            float facingAngle = Mathf.Min(maxFacingAngle + (isHolding ? HoldFacingMargin : 0f), MaxFacingAngle);
            return interactor.IK.CanReach(pose.Entries[HandEntryIndex].Limb, targetPosition, maxArmExtension, pose.MaxLeanAngle, facingAngle);
        }

        private UniTask MoveKeyAsync(IKPoseHandle handle, Transform keyhole, float fromInsertion, float toInsertion, float fromAngle, float toAngle, IKBlendSettings settings, CancellationToken cancellationToken)
        {
            var entry = handle.Pose.Entries[HandEntryIndex];
            var handTarget = entry.Target;
            var gripPoint = GetKeyGripPoint(entry.Limb);
            _keyTween = Tween.Custom(this, 0f, 1f, settings.Duration, (doorLock, progress) =>
                doorLock.PlaceKeyTarget(handTarget, keyhole, gripPoint, Mathf.Lerp(fromInsertion, toInsertion, progress), Mathf.Lerp(fromAngle, toAngle, progress)), settings.Ease);
            return _keyTween.ToUniTask().AttachExternalCancellation(cancellationToken).AttachExternalCancellation(handle.Token);
        }

        private Transform GetKeyGripPoint(AvatarIKGoal limb)
        {
            Debug.Assert(limb is AvatarIKGoal.LeftHand or AvatarIKGoal.RightHand, $"{name}: only a hand can hold the key.", this);
            return limb == AvatarIKGoal.LeftHand ? keyLeftGripPoint : keyRightGripPoint;
        }

        private float GetTurnAngle(AvatarIKGoal limb)
        {
            return limb == AvatarIKGoal.LeftHand ? -rightHandTurnAngle : rightHandTurnAngle;
        }

        private void PlaceKeyTarget(Transform handTarget, Transform keyhole, Transform gripPoint, float insertion, float angle)
        {
            Pose targetPose = GetKeyTargetPose(keyhole, gripPoint, insertion, angle);
            handTarget.SetPositionAndRotation(targetPose.position, targetPose.rotation);
        }

        private Pose GetKeyTargetPose(Transform keyhole, Transform gripPoint, float insertion, float angle)
        {
            Vector3 gripLocalPosition = keyModel.InverseTransformPoint(gripPoint.position);
            Quaternion gripLocalRotation = Quaternion.Inverse(keyModel.rotation) * gripPoint.rotation;
            Quaternion tipRotation = keyhole.rotation * Quaternion.AngleAxis(angle, Vector3.forward);
            Vector3 tipPosition = keyhole.position + keyhole.forward * Mathf.Lerp(-approachDistance, insertDepth, insertion);
            Quaternion keyRotation = tipRotation * Quaternion.Inverse(_keyTipLocalRotation);
            Vector3 keyPosition = tipPosition - keyRotation * _keyTipLocalPosition;
            return new Pose(keyPosition + keyRotation * gripLocalPosition, keyRotation * gripLocalRotation);
        }
    }
}
