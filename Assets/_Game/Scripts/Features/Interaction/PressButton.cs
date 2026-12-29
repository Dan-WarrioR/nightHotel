using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using PrimeTween;
using Sirenix.OdinInspector;
using UltEvents;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    public sealed class PressButton : MonoBehaviour, IInteractable
    {
        private const int HandEntryIndex = 0;
        private const float FullGrip = 1f;
        private const float MinFacingSqrDistance = 0.0001f;

        [SerializeField, Required, FoldoutGroup("References")] private IKPose pressPose;
        [SerializeField, Required, FoldoutGroup("References")] private Transform cap;
        [SerializeField] private UltEvent pressed = new();
        [SerializeField, BoxGroup("Hand"), Range(0.5f, 1f)] private float maxArmExtension = 1f;
        [SerializeField, BoxGroup("Hand"), Range(0f, 90f)] private float maxFacingAngle = 70f;
        [SerializeField, BoxGroup("Press")] private float hoverHeight = 0.04f;
        [SerializeField, BoxGroup("Press")] private float pressDepth = 0.008f;
        [SerializeField, BoxGroup("Press")] private IKBlendSettings tap = new(0.12f, Ease.InQuad);
        [SerializeField, BoxGroup("Press")] private float holdDuration = 0.05f;
        [SerializeField, BoxGroup("Press")] private IKBlendSettings lift = new(0.18f, Ease.OutQuad);

        public bool CanInteract => !_isBusy;

        private bool _isBusy;
        private Tween _pressTween;
        private Transform _handTarget;
        private Vector3 _targetRestPosition;
        private Vector3 _capRestPosition;

        public bool CanInteractWith(Character interactor)
        {
            var entry = pressPose.Entries[HandEntryIndex];
            return CanInteract && interactor.IK.CanReach(entry.Limb, entry.Target.position, maxArmExtension, pressPose.MaxLeanAngle, maxFacingAngle);
        }

        public bool Interact(Character interactor)
        {
            FaceToward(interactor.transform.position);
            ApplyHeight(hoverHeight);
            if (!CanInteractWith(interactor) || !interactor.IK.TryPlay(pressPose, IKPriority.Interaction, out var handle))
            {
                ApplyHeight(0f);
                return false;
            }

            _isBusy = true;
            PressAsync(handle, destroyCancellationToken).Forget();
            return true;
        }

        private void Awake()
        {
            Debug.Assert(pressPose.Entries.Count == 1, $"{name}: press pose must drive exactly one hand.", this);
            Debug.Assert(hoverHeight > 0f && pressDepth > 0f, $"{name}: hover height and press depth must be positive.", this);
            _handTarget = pressPose.Entries[HandEntryIndex].Target;
            _targetRestPosition = _handTarget.localPosition;
            _capRestPosition = cap.localPosition;
        }

        private void FaceToward(Vector3 point)
        {
            Vector3 toPoint = Vector3.ProjectOnPlane(pressPose.transform.position - point, Vector3.up);
            if (toPoint.sqrMagnitude >= MinFacingSqrDistance)
            {
                pressPose.transform.rotation = Quaternion.LookRotation(toPoint, Vector3.up);
            }
        }

        private async UniTaskVoid PressAsync(IKPoseHandle handle, CancellationToken cancellationToken)
        {
            try
            {
                await UniTask.WhenAll(handle.BlendInAsync(cancellationToken), handle.GripAsync(FullGrip, pressPose.BlendIn, cancellationToken));
                await MoveAsync(handle, hoverHeight, -pressDepth, tap, cancellationToken);
                pressed.Invoke();
                await UniTask.Delay(TimeSpan.FromSeconds(holdDuration), cancellationToken: cancellationToken).AttachExternalCancellation(handle.Token);
                await MoveAsync(handle, -pressDepth, hoverHeight, lift, cancellationToken);
                await UniTask.WhenAll(handle.BlendOutAsync(cancellationToken), handle.GripAsync(0f, pressPose.BlendOut, cancellationToken));
            }
            catch (OperationCanceledException) when (handle.IsReleased && !cancellationToken.IsCancellationRequested)
            {
            }
            finally
            {
                _pressTween.Stop();
                handle.Release();
                if (_handTarget && cap)
                {
                    ApplyHeight(0f);
                }

                _isBusy = false;
            }
        }

        private UniTask MoveAsync(IKPoseHandle handle, float fromHeight, float toHeight, IKBlendSettings settings, CancellationToken cancellationToken)
        {
            _pressTween = Tween.Custom(this, fromHeight, toHeight, settings.Duration, (button, height) => button.ApplyHeight(height), settings.Ease);
            return _pressTween.ToUniTask().AttachExternalCancellation(cancellationToken).AttachExternalCancellation(handle.Token);
        }

        private void ApplyHeight(float height)
        {
            _handTarget.localPosition = _targetRestPosition + _handTarget.parent.InverseTransformVector(Vector3.up * height);
            cap.localPosition = _capRestPosition + cap.parent.InverseTransformVector(Vector3.down * Mathf.Max(0f, -height));
        }
    }
}
