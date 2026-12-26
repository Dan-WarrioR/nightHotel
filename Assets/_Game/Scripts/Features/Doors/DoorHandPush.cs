using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters;
using NightHotel.Features.Characters.IK;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Doors
{
    [DefaultExecutionOrder(ExecutionOrder)]
    public sealed class DoorHandPush : MonoBehaviour
    {
        private sealed class Pusher
        {
            public Pusher(Character character)
            {
                Character = character;
            }

            public Character Character { get; }
            public IKPoseHandle Handle { get; set; }
            public bool IsBlendingOut { get; set; }
        }

        private const int ExecutionOrder = -50;
        private const int HandEntryIndex = 0;
        private const float FullGrip = 1f;
        private const float MaxFacingAngle = 90f;
        private const float HoldAngleMargin = 15f;
        private const float HoldArmExtensionMargin = 0.1f;
        private const float HoldForwardReachMargin = 0.05f;
        private const float PushWeightThreshold = 0.8f;
        private const float GizmoLineThickness = 2f;
        private static readonly Color SlideGizmoColor = Color.cyan;
        private static readonly Color ReachGizmoColor = new(0.3f, 0.6f, 1f);
        private static readonly Color PushGizmoColor = new(1f, 0.55f, 0f);

        [SerializeField, Required, FoldoutGroup("References")] private DoorSwing swing;
        [SerializeField, Required, FoldoutGroup("References")] private Transform hinge;
        [SerializeField, Required, FoldoutGroup("References")] private BoxCollider leafCollider;
        [SerializeField, Required, FoldoutGroup("References")] private IKPose frontPose;
        [SerializeField, Required, FoldoutGroup("References")] private IKPose backPose;
        [SerializeField, Range(0f, 90f)] private float reachMaxAngle = 60f;
        [SerializeField, Range(0.5f, 1f)] private float maxArmExtension = 1f;
        [SerializeField, Range(0.3f, 1f)] private float pushArmExtension = 0.7f;
        [SerializeField, Range(0f, 0.8f)] private float minForwardReach = 0.35f;
        [SerializeField, Range(0f, 3f)] private float crossBodyForwardSlope = 1f;
        [SerializeField] private float edgeMargin = 0.15f;

        private readonly List<Pusher> _pushers = new();
        private Vector3 _leafDirection;
        private float _leafStart;
        private float _leafEnd;

#if UNITY_EDITOR
        private void OnValidate()
        {
            swing ??= GetComponent<DoorSwing>();
        }
#endif

        private void Awake()
        {
            Debug.Assert(frontPose.Entries.Count == 1 && backPose.Entries.Count == 1, $"{name}: door hand poses must drive exactly one limb.", this);
            Debug.Assert(frontPose.Entries[HandEntryIndex].Limb == backPose.Entries[HandEntryIndex].Limb, $"{name}: front and back hand poses must drive the same limb.", this);

            MeasureLeaf(out _leafDirection, out _leafStart, out _leafEnd);
            Debug.Assert(_leafDirection != Vector3.zero, $"{name}: leaf center must be offset from the hinge axis.", this);
            Debug.Assert(_leafStart < _leafEnd, $"{name}: edge margin leaves no room on the leaf.", this);
            Debug.Assert(pushArmExtension < maxArmExtension, $"{name}: the hand must touch the door before it pushes it.", this);
            Debug.Assert(minForwardReach < pushArmExtension, $"{name}: the hand must stay in front of the shoulder while it pushes.", this);
        }

        private void OnDisable()
        {
            foreach (var pusher in _pushers)
            {
                pusher.Handle?.Release();
            }

            _pushers.Clear();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other is CharacterController && other.TryGetComponent(out Character character) && FindPusherIndex(character) < 0)
            {
                _pushers.Add(new Pusher(character));
            }
        }

        private void OnTriggerExit(Collider other)
        {
            if (other is not CharacterController || !other.TryGetComponent(out Character character))
            {
                return;
            }

            int pusherIndex = FindPusherIndex(character);
            if (pusherIndex < 0)
            {
                return;
            }

            var pusher = _pushers[pusherIndex];
            _pushers.RemoveAt(pusherIndex);
            if (pusher.Handle != null && !pusher.Handle.IsReleased && !pusher.IsBlendingOut)
            {
                pusher.IsBlendingOut = true;
                BlendAsync(pusher, pusher.Handle, false, destroyCancellationToken).Forget();
            }
        }

        private void LateUpdate()
        {
            for (int pusherIndex = _pushers.Count - 1; pusherIndex >= 0; pusherIndex--)
            {
                var pusher = _pushers[pusherIndex];
                if (pusher.Character == null)
                {
                    pusher.Handle?.Release();
                    _pushers.RemoveAt(pusherIndex);
                    continue;
                }

                UpdatePusher(pusher);
            }
        }

        private void UpdatePusher(Pusher pusher)
        {
            if (pusher.Handle != null && pusher.Handle.IsReleased)
            {
                pusher.Handle = null;
                pusher.IsBlendingOut = false;
            }

            var frame = pusher.Character.IK.GetFrame(frontPose.Entries[HandEntryIndex].Limb);
            if (frame == null)
            {
                return;
            }

            var characterTransform = pusher.Character.transform;
            var leafTransform = leafCollider.transform;
            Vector3 leafNormal = leafTransform.forward;
            bool isFront = Vector3.Dot(characterTransform.position - leafTransform.position, leafNormal) >= 0f;
            var sidePose = isFront ? frontPose : backPose;
            var target = GetSlidTarget(sidePose, frame.RootBone.position);
            bool isHolding = pusher.Handle != null && !pusher.IsBlendingOut && pusher.Handle.Pose == sidePose;
            bool isReaching = IsFacing(characterTransform, isFront ? -leafNormal : leafNormal, isHolding)
                && IsWithinArmReach(frame, target.Position, isHolding)
                && IsInFrontOfShoulder(frame, characterTransform, target.Position, isHolding);
            var wantedPose = isReaching && !swing.IsLocked && swing.OpensAwayFrom(characterTransform.position) ? sidePose : null;

            if (pusher.Handle == null)
            {
                if (wantedPose != null && pusher.Character.IK.TryPlay(wantedPose, IKPriority.Interaction, out var handle))
                {
                    handle.SetTarget(HandEntryIndex, target);
                    pusher.Handle = handle;
                    BlendAsync(pusher, handle, true, destroyCancellationToken).Forget();
                }

                return;
            }

            if (pusher.Handle.Pose == sidePose)
            {
                pusher.Handle.SetTarget(HandEntryIndex, target);
                if (isReaching && !pusher.IsBlendingOut && pusher.Handle.Weight >= PushWeightThreshold)
                {
                    PushWithHand(frame, target.Position);
                }
            }

            bool shouldHold = pusher.Handle.Pose == wantedPose;
            if (shouldHold == pusher.IsBlendingOut)
            {
                pusher.IsBlendingOut = !shouldHold;
                BlendAsync(pusher, pusher.Handle, shouldHold, destroyCancellationToken).Forget();
            }
        }

        private IKTarget GetSlidTarget(IKPose pose, Vector3 shoulder)
        {
            var authoredTarget = pose.Entries[HandEntryIndex].Target;
            Vector3 localPosition = hinge.InverseTransformPoint(authoredTarget.position);
            Quaternion localRotation = Quaternion.Inverse(hinge.rotation) * authoredTarget.rotation;
            float shoulderAlongLeaf = Vector3.Dot(hinge.InverseTransformPoint(shoulder), _leafDirection);
            float targetAlongLeaf = Mathf.Clamp(shoulderAlongLeaf, _leafStart, _leafEnd);
            localPosition += _leafDirection * (targetAlongLeaf - Vector3.Dot(localPosition, _leafDirection));
            return IKTarget.InSpace(hinge, localPosition, localRotation);
        }

        private bool IsFacing(Transform characterTransform, Vector3 towardLeaf, bool isHolding)
        {
            float maxAngle = Mathf.Min(reachMaxAngle + (isHolding ? HoldAngleMargin : 0f), MaxFacingAngle);
            return Vector3.Dot(characterTransform.forward, towardLeaf) >= Mathf.Cos(maxAngle * Mathf.Deg2Rad);
        }

        private bool IsWithinArmReach(LimbFrame frame, Vector3 targetPosition, bool isHolding)
        {
            float armExtension = maxArmExtension + (isHolding ? HoldArmExtensionMargin : 0f);
            return frame.CanReach(targetPosition, armExtension);
        }

        private bool IsInFrontOfShoulder(LimbFrame frame, Transform characterTransform, Vector3 targetPosition, bool isHolding)
        {
            float forwardReach = Vector3.Dot(targetPosition - frame.RootBone.position, characterTransform.forward);
            float handSide = frontPose.Entries[HandEntryIndex].Limb is AvatarIKGoal.LeftHand or AvatarIKGoal.LeftFoot ? -1f : 1f;
            float acrossBody = Mathf.Max(0f, -handSide * Vector3.Dot(targetPosition - characterTransform.position, characterTransform.right));
            float minReach = minForwardReach - (isHolding ? HoldForwardReachMargin : 0f);
            return forwardReach >= frame.Length * minReach + acrossBody * crossBodyForwardSlope;
        }

        private void PushWithHand(LimbFrame frame, Vector3 targetPosition)
        {
            Vector3 shoulder = frame.RootBone.position;
            float pushReach = frame.Length * pushArmExtension;
            float heightOffset = Vector3.Dot(shoulder - targetPosition, hinge.up);
            float planarReach = Mathf.Sqrt(Mathf.Max(0f, pushReach * pushReach - heightOffset * heightOffset));
            if (planarReach > 0f)
            {
                swing.PushFrom(shoulder, planarReach);
            }
        }

        private void MeasureLeaf(out Vector3 leafDirection, out float leafStart, out float leafEnd)
        {
            var leafTransform = leafCollider.transform;
            Vector3 leafCenter = hinge.InverseTransformPoint(leafTransform.TransformPoint(leafCollider.center));
            leafDirection = Vector3.ProjectOnPlane(hinge.InverseTransformDirection(leafTransform.right), Vector3.up).normalized;
            float leafCenterAlong = Vector3.Dot(leafCenter, leafDirection);
            if (leafCenterAlong < 0f)
            {
                leafDirection = -leafDirection;
                leafCenterAlong = -leafCenterAlong;
            }

            float leafHalfWidth = leafCollider.size.x * leafTransform.lossyScale.x * 0.5f;
            leafStart = leafCenterAlong - leafHalfWidth + edgeMargin;
            leafEnd = leafCenterAlong + leafHalfWidth - edgeMargin;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            if (hinge == null || leafCollider == null)
            {
                return;
            }

            MeasureLeaf(out var leafDirection, out float leafStart, out float leafEnd);
            DrawSlideRangeGizmo(frontPose, leafDirection, leafStart, leafEnd);
            DrawSlideRangeGizmo(backPose, leafDirection, leafStart, leafEnd);
            if (!Application.isPlaying || frontPose == null || frontPose.Entries.Count == 0)
            {
                return;
            }

            foreach (var pusher in _pushers)
            {
                var frame = pusher.Character != null ? pusher.Character.IK.GetFrame(frontPose.Entries[HandEntryIndex].Limb) : null;
                if (frame == null)
                {
                    continue;
                }

                Vector3 shoulder = frame.RootBone.position;
                float armLength = frame.Length;
                UnityEditor.Handles.color = ReachGizmoColor;
                UnityEditor.Handles.DrawWireDisc(shoulder, hinge.up, armLength * maxArmExtension, GizmoLineThickness);
                UnityEditor.Handles.color = PushGizmoColor;
                UnityEditor.Handles.DrawWireDisc(shoulder, hinge.up, armLength * pushArmExtension, GizmoLineThickness);
            }
        }

        private void DrawSlideRangeGizmo(IKPose pose, Vector3 leafDirection, float leafStart, float leafEnd)
        {
            if (pose == null || pose.Entries.Count == 0 || pose.Entries[HandEntryIndex].Target == null)
            {
                return;
            }

            Vector3 localTarget = hinge.InverseTransformPoint(pose.Entries[HandEntryIndex].Target.position);
            Vector3 acrossLeaf = localTarget - leafDirection * Vector3.Dot(localTarget, leafDirection);
            UnityEditor.Handles.color = SlideGizmoColor;
            UnityEditor.Handles.DrawLine(hinge.TransformPoint(acrossLeaf + leafDirection * leafStart), hinge.TransformPoint(acrossLeaf + leafDirection * leafEnd), GizmoLineThickness);
        }
#endif

        private async UniTaskVoid BlendAsync(Pusher pusher, IKPoseHandle handle, bool isHolding, CancellationToken cancellationToken)
        {
            var pose = handle.Pose;
            try
            {
                await (isHolding
                    ? UniTask.WhenAll(handle.BlendInAsync(cancellationToken), handle.GripAsync(FullGrip, pose.BlendIn, cancellationToken))
                    : UniTask.WhenAll(handle.BlendOutAsync(cancellationToken), handle.GripAsync(0f, pose.BlendOut, cancellationToken)));
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (!isHolding && pusher.IsBlendingOut && pusher.Handle == handle)
            {
                handle.Release();
                pusher.Handle = null;
                pusher.IsBlendingOut = false;
            }
        }

        private int FindPusherIndex(Character character)
        {
            return _pushers.FindIndex(pusher => pusher.Character == character);
        }
    }
}
