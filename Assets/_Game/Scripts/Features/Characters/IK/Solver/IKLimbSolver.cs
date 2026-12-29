using NightHotel.Features.Characters.IK.Data;
using NightHotel.GameData.IK;
using UnityEngine;

namespace NightHotel.Features.Characters.IK.Solver
{
    public static class IKLimbSolver
    {
        private const float MinSqrMagnitude = 0.000001f;
        private const float MaxReachFraction = 0.9999f;
        private const int WrapSearchSteps = 6;

        public static void Solve(LimbFrame frame, in IKGoal goal, HandPose handPose, Collider wrapSurface, IKAnchor anchor)
        {
            Debug.Assert(frame != null, "IK limb frame is null.");
            bool isFingertipAnchor = anchor == IKAnchor.IndexFingertip && frame.HasFingers;
            Debug.Assert(!isFingertipAnchor || wrapSurface == null, "A fingertip anchor shapes the fingers before the arm moves, so it cannot wrap a surface.");
            bool hasHandPose = handPose != null && frame.HasFingers && goal.Grip > 0f;
            if (hasHandPose && isFingertipAnchor)
            {
                ApplyHandPose(frame, handPose, Mathf.Clamp01(goal.Grip), null);
            }

            if (goal.Weight > 0f)
            {
                Quaternion boneRotation = frame.GetBoneRotation(goal.Rotation);
                Vector3 bonePosition = isFingertipAnchor && frame.TryGetLocalFingertip(LimbFrame.IndexFingerIndex, out Vector3 localFingertip)
                    ? frame.GetBonePosition(goal.Position, boneRotation, localFingertip)
                    : frame.GetBonePosition(goal.Position, boneRotation);
                SolveChain(frame, bonePosition, goal.Hint, Mathf.Clamp01(goal.Weight));
                var endBone = frame.EndBone;
                endBone.rotation = Quaternion.Slerp(endBone.rotation, boneRotation, Mathf.Clamp01(goal.RotationWeight));
            }

            if (hasHandPose && !isFingertipAnchor)
            {
                ApplyHandPose(frame, handPose, Mathf.Clamp01(goal.Grip), wrapSurface);
            }
        }

        private static void SolveChain(LimbFrame frame, Vector3 endTarget, Vector3 hint, float weight)
        {
            var rootBone = frame.RootBone;
            var middleBone = frame.MiddleBone;
            var endBone = frame.EndBone;
            Vector3 rootPosition = rootBone.position;
            Vector3 target = Vector3.Lerp(endBone.position, endTarget, weight);

            float upperLength = Vector3.Distance(rootPosition, middleBone.position);
            float lowerLength = Vector3.Distance(middleBone.position, endBone.position);
            float targetDistance = Mathf.Min(Vector3.Distance(rootPosition, target), (upperLength + lowerLength) * MaxReachFraction);

            Vector3 middleToRoot = rootPosition - middleBone.position;
            Vector3 middleToEnd = endBone.position - middleBone.position;
            float bendCosine = (upperLength * upperLength + lowerLength * lowerLength - targetDistance * targetDistance) / (2f * upperLength * lowerLength);
            float bendAngle = Mathf.Acos(Mathf.Clamp(bendCosine, -1f, 1f)) * Mathf.Rad2Deg;
            Vector3 bendAxis = Vector3.Cross(middleToRoot, middleToEnd);
            if (bendAxis.sqrMagnitude < MinSqrMagnitude)
            {
                bendAxis = Vector3.Cross(hint - middleBone.position, middleToEnd);
            }

            if (bendAxis.sqrMagnitude >= MinSqrMagnitude)
            {
                float bendDelta = bendAngle - Vector3.Angle(middleToRoot, middleToEnd);
                middleBone.rotation = Quaternion.AngleAxis(bendDelta, bendAxis.normalized) * middleBone.rotation;
            }

            Vector3 rootToTarget = target - rootPosition;
            if (rootToTarget.sqrMagnitude < MinSqrMagnitude)
            {
                return;
            }

            rootBone.rotation = Quaternion.FromToRotation(endBone.position - rootPosition, rootToTarget) * rootBone.rotation;

            Vector3 reachAxis = rootToTarget.normalized;
            Vector3 middleOffset = Vector3.ProjectOnPlane(middleBone.position - rootPosition, reachAxis);
            Vector3 hintOffset = Vector3.ProjectOnPlane(hint - rootPosition, reachAxis);
            if (middleOffset.sqrMagnitude >= MinSqrMagnitude && hintOffset.sqrMagnitude >= MinSqrMagnitude)
            {
                float twistAngle = Vector3.SignedAngle(middleOffset, hintOffset, reachAxis) * weight;
                rootBone.rotation = Quaternion.AngleAxis(twistAngle, reachAxis) * rootBone.rotation;
            }
        }

        private static void ApplyHandPose(LimbFrame frame, HandPose handPose, float grip, Collider wrapSurface)
        {
            Vector3 palmNormal = -frame.Up;
            Vector3 fingerHinge = Vector3.Cross(frame.Forward, palmNormal).normalized;
            float straighten = handPose.Straighten * grip;
            for (int fingerIndex = 0; fingerIndex < HandPose.FingerCount; fingerIndex++)
            {
                bool isThumb = fingerIndex == LimbFrame.ThumbIndex;
                Vector3 hinge = isThumb ? GetThumbHinge(frame, palmNormal) : fingerHinge;
                if (hinge == Vector3.zero)
                {
                    continue;
                }

                for (int jointIndex = 0; jointIndex < HandPose.JointsPerFinger; jointIndex++)
                {
                    var joint = frame.GetFingerJoint(fingerIndex, jointIndex);
                    if (joint == null)
                    {
                        continue;
                    }

                    if (straighten > 0f)
                    {
                        joint.localRotation = Quaternion.Slerp(joint.localRotation, frame.GetFingerRestRotation(fingerIndex, jointIndex), straighten);
                    }

                    float curlAngle = handPose.GetCurlAngle(fingerIndex, jointIndex) * grip;
                    if (wrapSurface != null)
                    {
                        curlAngle = GetWrapAngle(frame, fingerIndex, jointIndex, hinge, curlAngle, wrapSurface);
                    }

                    joint.rotation = Quaternion.AngleAxis(curlAngle, hinge) * joint.rotation;
                }
            }
        }

        private static float GetWrapAngle(LimbFrame frame, int fingerIndex, int jointIndex, Vector3 hinge, float curlAngle, Collider wrapSurface)
        {
            var joint = frame.GetFingerJoint(fingerIndex, jointIndex);
            Quaternion startRotation = joint.rotation;
            joint.rotation = Quaternion.AngleAxis(curlAngle, hinge) * startRotation;
            if (!TouchesSurface(frame, fingerIndex, jointIndex, wrapSurface))
            {
                joint.rotation = startRotation;
                return curlAngle;
            }

            float freeFraction = 0f;
            float touchingFraction = 1f;
            for (int step = 0; step < WrapSearchSteps; step++)
            {
                float fraction = (freeFraction + touchingFraction) * 0.5f;
                joint.rotation = Quaternion.AngleAxis(curlAngle * fraction, hinge) * startRotation;
                if (TouchesSurface(frame, fingerIndex, jointIndex, wrapSurface))
                {
                    touchingFraction = fraction;
                }
                else
                {
                    freeFraction = fraction;
                }
            }

            joint.rotation = startRotation;
            return curlAngle * freeFraction;
        }

        private static bool TouchesSurface(LimbFrame frame, int fingerIndex, int firstJointIndex, Collider wrapSurface)
        {
            for (int jointIndex = firstJointIndex; jointIndex < HandPose.JointsPerFinger; jointIndex++)
            {
                if (!frame.TryGetFingerSegment(fingerIndex, jointIndex, out Vector3 start, out Vector3 end))
                {
                    continue;
                }

                Vector3 segment = end - start;
                float length = segment.magnitude;
                if (length > 0f && wrapSurface.Raycast(new Ray(start, segment / length), out _, length))
                {
                    return true;
                }
            }

            return false;
        }

        private static Vector3 GetThumbHinge(LimbFrame frame, Vector3 palmNormal)
        {
            var thumbProximal = frame.GetFingerJoint(LimbFrame.ThumbIndex, 0);
            var thumbIntermediate = frame.GetFingerJoint(LimbFrame.ThumbIndex, 1);
            if (thumbProximal == null || thumbIntermediate == null)
            {
                return Vector3.zero;
            }

            return Vector3.Cross(thumbIntermediate.position - thumbProximal.position, palmNormal).normalized;
        }
    }
}
