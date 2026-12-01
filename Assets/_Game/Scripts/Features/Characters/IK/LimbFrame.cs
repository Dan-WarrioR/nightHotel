using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    public sealed class LimbFrame
    {
        public const int FingerCount = 5;
        public const int JointsPerFinger = 3;
        public const int ThumbIndex = 0;
        private const int IndexFingerIndex = 1;
        private const int MiddleFingerIndex = 2;
        private const int LittleFingerIndex = 4;
        private const float PalmCenterFraction = 0.5f;
        private const float MinDirectionSqrMagnitude = 0.0001f;

        public Transform CharacterRoot { get; }
        public Transform EndBone { get; }
        public Transform RootBone { get; }
        public bool HasFingers => _fingerJoints != null;
        public Vector3 Forward => EndBone.rotation * _localForward;
        public Vector3 Up => EndBone.rotation * _localUp;
        public Vector3 AnchorPosition => EndBone.TransformPoint(_localAnchor);
        public Quaternion AnchorRotation => Quaternion.LookRotation(Forward, Up);

        private readonly Vector3 _localForward;
        private readonly Vector3 _localUp;
        private readonly Vector3 _localAnchor;
        private readonly Transform[] _fingerJoints;
        private readonly Quaternion _inverseLocalFrame;

        private LimbFrame(Transform characterRoot, Transform endBone, Transform rootBone, Vector3 localForward, Vector3 localUp, Vector3 localAnchor, Transform[] fingerJoints)
        {
            CharacterRoot = characterRoot;
            EndBone = endBone;
            RootBone = rootBone;
            _localForward = localForward;
            _localUp = localUp;
            _localAnchor = localAnchor;
            _fingerJoints = fingerJoints;
            _inverseLocalFrame = Quaternion.Inverse(Quaternion.LookRotation(localForward, localUp));
        }

        public static bool TryCreate(Animator animator, AvatarIKGoal goal, out LimbFrame frame)
        {
            bool isLeft = goal is AvatarIKGoal.LeftHand or AvatarIKGoal.LeftFoot;
            return goal is AvatarIKGoal.LeftHand or AvatarIKGoal.RightHand
                ? TryCreateHand(animator, isLeft, out frame)
                : TryCreateFoot(animator, isLeft, out frame);
        }

        public Transform GetFingerJoint(int fingerIndex, int jointIndex)
        {
            Debug.Assert(HasFingers, "Limb has no fingers.");
            return _fingerJoints[fingerIndex * JointsPerFinger + jointIndex];
        }

        public Quaternion GetBoneRotation(Quaternion targetRotation)
        {
            return targetRotation * _inverseLocalFrame;
        }

        public Vector3 GetBonePosition(Vector3 anchorPosition, Quaternion boneRotation)
        {
            return anchorPosition - boneRotation * Vector3.Scale(_localAnchor, EndBone.lossyScale);
        }

        private static bool TryCreateHand(Animator animator, bool isLeft, out LimbFrame frame)
        {
            frame = null;
            Transform hand = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftHand : HumanBodyBones.RightHand);
            Transform upperArm = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperArm : HumanBodyBones.RightUpperArm);
            Transform indexProximal = animator.GetBoneTransform(GetFingerBone(isLeft, IndexFingerIndex, 0));
            Transform middleProximal = animator.GetBoneTransform(GetFingerBone(isLeft, MiddleFingerIndex, 0));
            Transform littleProximal = animator.GetBoneTransform(GetFingerBone(isLeft, LittleFingerIndex, 0));
            if (hand == null || upperArm == null || indexProximal == null || middleProximal == null || littleProximal == null)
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

            var fingerJoints = new Transform[FingerCount * JointsPerFinger];
            for (int fingerIndex = 0; fingerIndex < FingerCount; fingerIndex++)
            {
                for (int jointIndex = 0; jointIndex < JointsPerFinger; jointIndex++)
                {
                    fingerJoints[fingerIndex * JointsPerFinger + jointIndex] = animator.GetBoneTransform(GetFingerBone(isLeft, fingerIndex, jointIndex));
                }
            }

            Vector3 localAnchor = hand.InverseTransformPoint(Vector3.Lerp(hand.position, middleProximal.position, PalmCenterFraction));
            frame = new LimbFrame(animator.transform, hand, upperArm,localForward, -localPalmNormal.normalized, localAnchor, fingerJoints);
            return true;
        }

        private static bool TryCreateFoot(Animator animator, bool isLeft, out LimbFrame frame)
        {
            frame = null;
            Transform foot = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
            Transform upperLeg = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftUpperLeg : HumanBodyBones.RightUpperLeg);
            Transform toes = animator.GetBoneTransform(isLeft ? HumanBodyBones.LeftToes : HumanBodyBones.RightToes);
            if (foot == null || upperLeg == null)
            {
                return false;
            }

            Transform root = animator.transform;
            Vector3 forward = toes != null ? Vector3.ProjectOnPlane(toes.position - foot.position, root.up) : root.forward;
            if (forward.sqrMagnitude < MinDirectionSqrMagnitude)
            {
                forward = root.forward;
            }

            Vector3 localForward = foot.InverseTransformDirection(forward.normalized);
            Vector3 localUp = foot.InverseTransformDirection(root.up);
            frame = new LimbFrame(root, foot, upperLeg,localForward, localUp, Vector3.zero, null);
            return true;
        }

        private static HumanBodyBones GetFingerBone(bool isLeft, int fingerIndex, int jointIndex)
        {
            HumanBodyBones firstBone = isLeft ? HumanBodyBones.LeftThumbProximal : HumanBodyBones.RightThumbProximal;
            return firstBone + fingerIndex * JointsPerFinger + jointIndex;
        }
    }
}
