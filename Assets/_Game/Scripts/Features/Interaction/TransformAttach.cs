using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Core;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Interaction
{
    [DefaultExecutionOrder(LateExecutionOrder)]
    public sealed class TransformAttach : MonoBehaviour
    {
        private const int LateExecutionOrder = 200;

        [SerializeField, HideIf(nameof(HasGrip))] private Transform attachParent;
        [SerializeField, BoxGroup("Hand Grip")] private CharacterIK hand;
        [SerializeField, BoxGroup("Hand Grip")] private AvatarIKGoal limb = AvatarIKGoal.RightHand;
        [SerializeField, BoxGroup("Hand Grip")] private Transform gripPoint;
        [SerializeField, BoxGroup("Hand Grip")] private float gripAlignDelay;
        [SerializeField, BoxGroup("Hand Grip")] private IKBlendSettings gripAlign = new(0.35f, Ease.InOutQuad);

        public bool IsAttached { get; private set; }

        private bool HasGrip => hand && gripPoint;

        private TransformRest _rest;
        private bool _isAttachRequested;
        private CancellationTokenSource _alignLifetime;

        public void Attach()
        {
            if (IsAttached)
            {
                return;
            }

            if (!HasGrip && !attachParent)
            {
                Debug.LogError($"{name}: set an attach parent or a hand with a grip point.", this);
                return;
            }

            _isAttachRequested = true;
        }

        public void Detach()
        {
            _isAttachRequested = false;
            CancelAlign();
            if (!IsAttached)
            {
                return;
            }

            _rest.Restore(transform);
            IsAttached = false;
        }

        private void LateUpdate()
        {
            if (!_isAttachRequested)
            {
                return;
            }

            _isAttachRequested = false;
            _rest = new TransformRest(transform);
            IsAttached = true;
            if (!HasGrip)
            {
                transform.SetParent(attachParent, true);
                return;
            }

            var frame = hand.GetFrame(limb);
            Debug.Assert(frame != null, $"{name}: {limb} has no IK frame.", this);
            CancelAlign();
            _alignLifetime = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            AlignAsync(frame, _alignLifetime.Token).Forget();
        }

        private void OnDestroy()
        {
            CancelAlign();
        }

        private async UniTaskVoid AlignAsync(LimbFrame frame, CancellationToken cancellationToken)
        {
            try
            {
                transform.SetParent(frame.EndBone, true);
                await UniTask.Delay(TimeSpan.FromSeconds(gripAlignDelay), cancellationToken: cancellationToken);
                await HandAttachment.AttachAsync(frame, gripPoint, transform, gripAlign, cancellationToken);
            }
            catch (OperationCanceledException)
            {
            }
        }

        private void CancelAlign()
        {
            if (_alignLifetime == null)
            {
                return;
            }

            _alignLifetime.Cancel();
            _alignLifetime.Dispose();
            _alignLifetime = null;
        }
    }
}
