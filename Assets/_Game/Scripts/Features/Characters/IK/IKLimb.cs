using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    public sealed class IKLimb
    {
        private const Ease GripEase = Ease.OutQuad;
        private const Ease HoldEase = Ease.OutQuad;

        public LimbFrame Frame { get; }
        public IKTarget Target { get; set; }
        public float Weight { get; private set; }
        public float Grip { get; private set; }
        public Vector3 Offset { get; private set; }
        public bool IsAcquired => _owner != null;
        public bool IsActive => Weight > 0f && Target.IsValid;

        private object _owner;
        private Sequence _motion;

        public IKLimb(LimbFrame frame)
        {
            Debug.Assert(frame != null, "IK limb frame is null.");
            Frame = frame;
        }

        public bool TryAcquire(object owner)
        {
            Debug.Assert(owner != null, "IK limb owner is null.");
            if (_owner != null && _owner != owner)
            {
                return false;
            }

            _owner = owner;
            return true;
        }

        public void Release(object owner)
        {
            if (_owner != owner)
            {
                return;
            }

            if (_motion.isAlive)
            {
                _motion.Stop();
            }

            _owner = null;
            Target = default;
            Weight = 0f;
            Grip = 0f;
            Offset = Vector3.zero;
        }

        public UniTask ReachAsync(IKReachSettings settings, CancellationToken cancellationToken)
        {
            return PlayAsync(Sequence.Create(ArcTween(1f, settings)), cancellationToken);
        }

        public UniTask RetractAsync(IKReachSettings settings, CancellationToken cancellationToken)
        {
            return PlayAsync(Sequence.Create(ArcTween(0f, settings)), cancellationToken);
        }

        public UniTask GripAsync(float grip, float duration, CancellationToken cancellationToken)
        {
            return PlayAsync(Sequence.Create(GripTween(grip, duration)), cancellationToken);
        }

        public UniTask BlendAsync(float weight, float grip, float duration, Ease ease, CancellationToken cancellationToken)
        {
            Offset = Vector3.zero;
            Tween weightTween = Tween.Custom(this, Weight, weight, duration, (limb, value) => limb.Weight = Mathf.Clamp01(value), ease);
            return PlayAsync(Sequence.Create(weightTween).Group(GripTween(grip, duration)), cancellationToken);
        }

        public async UniTask GrabAsync(Transform grabPoint, Transform heldObject, IKReachSettings reach, float gripDuration, CancellationToken cancellationToken)
        {
            Debug.Assert(Frame.HasFingers, "Only a hand limb can grab.");
            Target = IKTarget.At(grabPoint);
            await ReachAsync(reach, cancellationToken);

            Target = Target.RelativeTo(Frame.CharacterRoot);
            await PlayAsync(Sequence.Create(GripTween(1f, gripDuration)).Group(HoldTween(grabPoint, heldObject, gripDuration)), cancellationToken);
        }

        private async UniTask PlayAsync(Sequence motion, CancellationToken cancellationToken)
        {
            Debug.Assert(IsAcquired, "IK limb must be acquired before it is animated.");
            if (_motion.isAlive)
            {
                _motion.Stop();
            }

            _motion = motion;
            try
            {
                await motion.ToUniTask().AttachExternalCancellation(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (motion.isAlive)
                {
                    motion.Stop();
                }

                throw;
            }
        }

        private Tween ArcTween(float weight, IKReachSettings settings)
        {
            float arcHeight = settings.ArcHeight;
            return Tween.Custom(this, Weight, weight, settings.Duration, (limb, value) => limb.SetArcWeight(value, arcHeight), settings.Ease);
        }

        private Tween GripTween(float grip, float duration)
        {
            return Tween.Custom(this, Grip, grip, duration, (limb, value) => limb.Grip = Mathf.Clamp01(value), GripEase);
        }

        private Tween HoldTween(Transform grabPoint, Transform heldObject, float duration)
        {
            Transform handBone = Frame.EndBone;
            Quaternion alignRotation = Frame.AnchorRotation * Quaternion.Inverse(grabPoint.rotation);
            Vector3 heldPosition = Frame.AnchorPosition + alignRotation * (heldObject.position - grabPoint.position);
            Quaternion heldRotation = alignRotation * heldObject.rotation;

            heldObject.SetParent(handBone, true);
            Vector3 startPosition = heldObject.localPosition;
            Quaternion startRotation = heldObject.localRotation;
            Vector3 endPosition = handBone.InverseTransformPoint(heldPosition);
            Quaternion endRotation = Quaternion.Inverse(handBone.rotation) * heldRotation;
            return Tween.Custom(heldObject, 0f, 1f, duration, (held, progress) =>
                held.SetLocalPositionAndRotation(Vector3.Lerp(startPosition, endPosition, progress), Quaternion.Slerp(startRotation, endRotation, progress)), HoldEase);
        }

        private void SetArcWeight(float weight, float arcHeight)
        {
            Weight = Mathf.Clamp01(weight);
            Offset = Frame.CharacterRoot.up * (arcHeight * Mathf.Sin(Mathf.PI * Weight));
        }
    }
}
