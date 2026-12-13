using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
using PrimeTween;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    public static class HandAttachment
    {
        public static async UniTask AttachAsync(LimbFrame hand, Transform grabPoint, Transform heldObject, IKBlendSettings settings, CancellationToken cancellationToken)
        {
            Debug.Assert(hand != null && hand.HasFingers, "Only a hand limb can hold an object.");
            var handBone = hand.EndBone;
            Quaternion alignRotation = hand.AnchorRotation * Quaternion.Inverse(grabPoint.rotation);
            Vector3 heldPosition = hand.AnchorPosition + alignRotation * (heldObject.position - grabPoint.position);
            Quaternion heldRotation = alignRotation * heldObject.rotation;

            heldObject.SetParent(handBone, true);
            Vector3 startPosition = heldObject.localPosition;
            Quaternion startRotation = heldObject.localRotation;
            Vector3 endPosition = handBone.InverseTransformPoint(heldPosition);
            Quaternion endRotation = Quaternion.Inverse(handBone.rotation) * heldRotation;
            Tween attach = Tween.Custom(heldObject, 0f, 1f, settings.Duration, (held, progress) =>
                held.SetLocalPositionAndRotation(Vector3.Lerp(startPosition, endPosition, progress), Quaternion.Slerp(startRotation, endRotation, progress)), settings.Ease);
            try
            {
                await attach.ToUniTask().AttachExternalCancellation(cancellationToken);
            }
            catch (OperationCanceledException)
            {
                if (attach.isAlive)
                {
                    attach.Stop();
                }

                throw;
            }
        }
    }
}
