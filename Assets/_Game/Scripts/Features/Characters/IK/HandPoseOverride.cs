using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Solver;
using NightHotel.GameData.IK;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    [DefaultExecutionOrder(10)]
    public sealed class HandPoseOverride : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private CharacterIK ik;
        [SerializeField, Required] private HandPose handPose;
        [SerializeField] private Collider wrapSurface;
        [SerializeField] private AvatarIKGoal[] hands = { AvatarIKGoal.LeftHand, AvatarIKGoal.RightHand, };
        [SerializeField] private bool keepAnimatedThumb;

        private readonly Quaternion[] _thumbRotations = new Quaternion[HandPose.JointsPerFinger];

#if UNITY_EDITOR
        private void OnValidate()
        {
            ik ??= GetComponentInChildren<CharacterIK>();
        }
#endif

        private void LateUpdate()
        {
            foreach (var hand in hands)
            {
                var frame = ik.GetFrame(hand);
                if (frame == null || !frame.HasFingers || ik.IsDriving(hand))
                {
                    continue;
                }

                var goal = new IKGoal
                {
                    Position = frame.AnchorPosition,
                    Rotation = frame.AnchorRotation,
                    Hint = frame.MiddleBone.position,
                    Weight = 0f,
                    RotationWeight = 0f,
                    Grip = 1f,
                };
                if (keepAnimatedThumb)
                {
                    StoreThumb(frame);
                }

                IKLimbSolver.Solve(frame, goal, handPose, wrapSurface, IKAnchor.Palm);
                if (keepAnimatedThumb)
                {
                    RestoreThumb(frame);
                }
            }
        }

        private void StoreThumb(LimbFrame frame)
        {
            for (int jointIndex = 0; jointIndex < HandPose.JointsPerFinger; jointIndex++)
            {
                var joint = frame.GetFingerJoint(LimbFrame.ThumbIndex, jointIndex);
                _thumbRotations[jointIndex] = joint ? joint.localRotation : Quaternion.identity;
            }
        }

        private void RestoreThumb(LimbFrame frame)
        {
            for (int jointIndex = 0; jointIndex < HandPose.JointsPerFinger; jointIndex++)
            {
                var joint = frame.GetFingerJoint(LimbFrame.ThumbIndex, jointIndex);
                if (joint)
                {
                    joint.localRotation = _thumbRotations[jointIndex];
                }
            }
        }
    }
}
