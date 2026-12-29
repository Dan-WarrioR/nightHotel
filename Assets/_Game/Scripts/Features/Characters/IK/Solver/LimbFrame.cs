using System;
using NightHotel.GameData.IK;
using UnityEngine;

namespace NightHotel.Features.Characters.IK.Solver
{
    public sealed class LimbFrame
    {
        public const int ThumbIndex = 0;
        public const int IndexFingerIndex = 1;
        private const int MiddleFingerIndex = 2;
        private const int LittleFingerIndex = 4;
        private const float PalmCenterFraction = 0.5f;
        private const float DistalLengthFraction = 0.8f;
        private const float HintMidpointFraction = 0.5f;
        private const float MinDirectionSqrMagnitude = 0.0001f;

        public Transform CharacterRoot { get; }
        public Transform RootBone { get; }
        public Transform MiddleBone { get; }
        public Transform EndBone { get; }
        public bool HasFingers => _fingerJoints != null;
        public Vector3 Forward => EndBone.rotation * _localForward;
        public Vector3 Up => EndBone.rotation * _localUp;
        public Vector3 AnchorPosition => EndBone.TransformPoint(_localAnchor);
        public Quaternion AnchorRotation => Quaternion.LookRotation(Forward, Up);
        public float Length => Vector3.Distance(RootBone.position, MiddleBone.position) + Vector3.Distance(MiddleBone.position, EndBone.position);
        public float Reach => Length + Vector3.Distance(EndBone.position, AnchorPosition);

        private readonly Vector3 _localForward;
        private readonly Vector3 _localUp;
        private readonly Vector3 _localAnchor;
        private readonly Transform[] _fingerJoints;
        private readonly Quaternion[] _fingerRestRotations;
        private readonly Vector3[] _localFingertips;
        private readonly Quaternion _inverseLocalFrame;

        private LimbFrame(Transform characterRoot, Transform rootBone, Transform middleBone, Transform endBone, Vector3 localForward, Vector3 localUp, Vector3 localAnchor, Transform[] fingerJoints, Vector3[] localFingertips)
        {
            CharacterRoot = characterRoot;
            RootBone = rootBone;
            MiddleBone = middleBone;
            EndBone = endBone;
            _localForward = localForward;
            _localUp = localUp;
            _localAnchor = localAnchor;
            _fingerJoints = fingerJoints;
            _localFingertips = localFingertips;
            _inverseLocalFrame = Quaternion.Inverse(Quaternion.LookRotation(localForward, localUp));
            if (fingerJoints != null)
            {
                _fingerRestRotations = new Quaternion[fingerJoints.Length];
                for (int jointSlot = 0; jointSlot < fingerJoints.Length; jointSlot++)
                {
                    _fingerRestRotations[jointSlot] = fingerJoints[jointSlot] != null ? fingerJoints[jointSlot].localRotation : Quaternion.identity;
                }
            }
        }

        public static bool TryCreate(Animator animator, AvatarIKGoal goal, out LimbFrame frame)
        {
            return TryCreate(animator.transform, animator.GetBoneTransform, goal, out frame);
        }

        public static bool TryCreate(Transform characterRoot, Func<HumanBodyBones, Transform> getBone, AvatarIKGoal goal, out LimbFrame frame)
        {
            Debug.Assert(characterRoot != null && getBone != null, "Limb frame needs a character root and a bone lookup.");
            bool isLeft = goal is AvatarIKGoal.LeftHand or AvatarIKGoal.LeftFoot;
            return goal is AvatarIKGoal.LeftHand or AvatarIKGoal.RightHand
                ? TryCreateHand(characterRoot, getBone, isLeft, out frame)
                : TryCreateFoot(characterRoot, getBone, isLeft, out frame);
        }

        public bool CanReach(Vector3 point, float extension)
        {
            return Vector3.Distance(RootBone.position, point) <= Reach * extension;
        }

        public Transform GetFingerJoint(int fingerIndex, int jointIndex)
        {
            Debug.Assert(HasFingers, "Limb has no fingers.");
            return _fingerJoints[fingerIndex * HandPose.JointsPerFinger + jointIndex];
        }

        public Quaternion GetFingerRestRotation(int fingerIndex, int jointIndex)
        {
            Debug.Assert(HasFingers, "Limb has no fingers.");
            return _fingerRestRotations[fingerIndex * HandPose.JointsPerFinger + jointIndex];
        }

        public bool TryGetFingerSegment(int fingerIndex, int jointIndex, out Vector3 start, out Vector3 end)
        {
            var joint = GetFingerJoint(fingerIndex, jointIndex);
            start = joint != null ? joint.position : Vector3.zero;
            end = start;
            if (joint == null)
            {
                return false;
            }

            if (jointIndex < HandPose.JointsPerFinger - 1)
            {
                var nextJoint = GetFingerJoint(fingerIndex, jointIndex + 1);
                if (nextJoint == null)
                {
                    return false;
                }

                end = nextJoint.position;
                return true;
            }

            Vector3 localFingertip = _localFingertips[fingerIndex];
            if (localFingertip == Vector3.zero)
            {
                return false;
            }

            end = joint.TransformPoint(localFingertip);
            return true;
        }

        public Quaternion GetBoneRotation(Quaternion targetRotation)
        {
            return targetRotation * _inverseLocalFrame;
        }

        public bool TryGetLocalFingertip(int fingerIndex, out Vector3 localFingertip)
        {
            Debug.Assert(HasFingers, "Limb has no fingers.");
            localFingertip = Vector3.zero;
            if (!TryGetFingerSegment(fingerIndex, HandPose.JointsPerFinger - 1, out _, out Vector3 fingertip))
            {
                return false;
            }

            localFingertip = EndBone.InverseTransformPoint(fingertip);
            return true;
        }

        public Vector3 GetBonePosition(Vector3 anchorPosition, Quaternion boneRotation)
        {
            return GetBonePosition(anchorPosition, boneRotation, _localAnchor);
        }

        public Vector3 GetBonePosition(Vector3 anchorPosition, Quaternion boneRotation, Vector3 localAnchor)
        {
            return anchorPosition - boneRotation * Vector3.Scale(localAnchor, EndBone.lossyScale);
        }

        public Vector3 GetDefaultHint(Vector3 endPosition, Vector3 hintOffset)
        {
            return Vector3.Lerp(RootBone.position, endPosition, HintMidpointFraction) + CharacterRoot.TransformDirection(hintOffset);
        }

        private static bool TryCreateHand(Transform characterRoot, Func<HumanBodyBones, Transform> getBone, bool isLeft, out LimbFrame frame)
        {
            frame = null;
            var hand = getBone(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            var lowerArm = getBone(isLeft ? HumanBodyBones.LeftLowerArm : HumanBodyBones.RightLowerArm);
            var upperArm = getBone(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            var indexProximal = getBone(GetFingerBone(isLeft, IndexFingerIndex, 0));
            var middleProximal = getBone(GetFingerBone(isLeft, MiddleFingerIndex, 0));
            var littleProximal = getBone(GetFingerBone(isLeft, LittleFingerIndex, 0));
            if (hand == null || lowerArm == null || upperArm == null || indexProximal == null || middleProximal == null || littleProximal == null)
            {
                return false;
            }

            Vector3 localForward = hand.InverseTransformDirection(middleProximal.position - hand.position).normalized;
            Vector3 localSide = hand.InverseTransformDirection(littleProximal.position - indexProximal.position).normalized;
            Vector3 localPalmNormal = Vector3.Cross(localSide, localForward) * (isLeft ? -1f : 1f);
            if (localForward == Vector3.zero || localPalmNormal.sqrMagnitude < MinDirectionSqrMagnitude)
            {
                return false;
            }

            var fingerJoints = new Transform[HandPose.FingerCount * HandPose.JointsPerFinger];
            for (int fingerIndex = 0; fingerIndex < HandPose.FingerCount; fingerIndex++)
            {
                for (int jointIndex = 0; jointIndex < HandPose.JointsPerFinger; jointIndex++)
                {
                    fingerJoints[fingerIndex * HandPose.JointsPerFinger + jointIndex] = getBone(GetFingerBone(isLeft, fingerIndex, jointIndex));
                }
            }

            var localFingertips = new Vector3[HandPose.FingerCount];
            for (int fingerIndex = 0; fingerIndex < HandPose.FingerCount; fingerIndex++)
            {
                var intermediate = fingerJoints[fingerIndex * HandPose.JointsPerFinger + 1];
                var distal = fingerJoints[fingerIndex * HandPose.JointsPerFinger + 2];
                if (intermediate != null && distal != null)
                {
                    localFingertips[fingerIndex] = distal.InverseTransformPoint(distal.position + (distal.position - intermediate.position) * DistalLengthFraction);
                }
            }

            Vector3 localAnchor = hand.InverseTransformPoint(Vector3.Lerp(hand.position, middleProximal.position, PalmCenterFraction));
            frame = new LimbFrame(characterRoot, upperArm, lowerArm, hand, localForward, -localPalmNormal.normalized, localAnchor, fingerJoints, localFingertips);
            return true;
        }

        private static bool TryCreateFoot(Transform characterRoot, Func<HumanBodyBones, Transform> getBone, bool isLeft, out LimbFrame frame)
        {
            frame = null;
            var foot = getBone(isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            var lowerLeg = getBone(isLeft ? HumanBodyBones.LeftLowerLeg : HumanBodyBones.RightLowerLeg);
            var upperLeg = getBone(isLeft ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            var toes = getBone(isLeft ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (foot == null || lowerLeg == null || upperLeg == null)
            {
                return false;
            }

            Vector3 forward = toes != null ? Vector3.ProjectOnPlane(toes.position - foot.position, characterRoot.up) : characterRoot.forward;
            if (forward.sqrMagnitude < MinDirectionSqrMagnitude)
            {
                forward = characterRoot.forward;
            }

            Vector3 localForward = foot.InverseTransformDirection(forward.normalized);
            Vector3 localUp = foot.InverseTransformDirection(characterRoot.up);
            frame = new LimbFrame(characterRoot, upperLeg, lowerLeg, foot, localForward, localUp, Vector3.zero, null, null);
            return true;
        }

        private static HumanBodyBones GetFingerBone(bool isLeft, int fingerIndex, int jointIndex)
        {
            HumanBodyBones firstBone = isLeft ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
            return firstBone + fingerIndex * HandPose.JointsPerFinger + jointIndex;
        }
    }
}
