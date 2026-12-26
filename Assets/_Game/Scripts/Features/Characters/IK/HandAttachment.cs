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
        public static void Attach(LimbFrame hand, Transform grabPoint, Transform heldObject)
        {
            GetHeldPose(hand, grabPoint, heldObject, out Vector3 heldPosition, out Quaternion heldRotation);
            heldObject.SetParent(hand.EndBone, true);
            heldObject.SetPositionAndRotation(heldPosition, heldRotation);
        }

        public static async UniTask AttachAsync(LimbFrame hand, Transform grabPoint, Transform heldObject, IKBlendSettings settings, CancellationToken cancellationToken)
        {
            GetHeldPose(hand, grabPoint, heldObject, out Vector3 heldPosition, out Quaternion heldRotation);
            var handBone = hand.EndBone;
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

        private static void GetHeldPose(LimbFrame hand, Transform grabPoint, Transform heldObject, out Vector3 heldPosition, out Quaternion heldRotation)
        {
            Debug.Assert(hand != null && hand.HasFingers, "Only a hand limb can hold an object.");
            Debug.Assert(grabPoint != null && heldObject != null, "Grab point or held object is missing.");
            Quaternion alignRotation = hand.AnchorRotation * Quaternion.Inverse(grabPoint.rotation);
            heldPosition = hand.AnchorPosition + alignRotation * (heldObject.position - grabPoint.position);
            heldRotation = alignRotation * heldObject.rotation;
        }
    }
}
