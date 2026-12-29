using System.Collections.Generic;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    [RequireComponent(typeof(Animator))]
    public sealed class CharacterIK : MonoBehaviour
    {
        private const int LimbCount = 4;
        private const int LeanSearchSteps = 10;
        private const float MinLeanAxisSqrMagnitude = 0.000001f;
        private const float MinFacingSqrDistance = 0.0001f;
        private static readonly AvatarIKGoal[] LeanLimbs = { AvatarIKGoal.LeftHand, AvatarIKGoal.RightHand };

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, BoxGroup("Lean"), Range(0.5f, 1f)] private float leanStartExtension = 0.95f;
        [SerializeField, BoxGroup("Default Hints")] private Vector3 leftHandHint = new(-0.15f, -0.25f, 0f);
        [SerializeField, BoxGroup("Default Hints")] private Vector3 rightHandHint = new(0.15f, -0.25f, 0f);
        [SerializeField, BoxGroup("Default Hints")] private Vector3 leftFootHint = new(0f, 0f, 0.3f);
        [SerializeField, BoxGroup("Default Hints")] private Vector3 rightFootHint = new(0f, 0f, 0.3f);

        public Transform Root => animator.transform;

        private readonly LimbFrame[] _frames = new LimbFrame[LimbCount];
        private readonly IKPoseHandle[] _owners = new IKPoseHandle[LimbCount];
        private readonly int[] _entryIndices = new int[LimbCount];
        private Transform _leanPivot;
        private Quaternion _appliedLean = Quaternion.identity;

#if UNITY_EDITOR
        private void OnValidate()
        {
            animator ??= GetComponent<Animator>();
        }
#endif

        public bool TryPlay(IKPose pose, IKPriority priority, out IKPoseHandle handle)
        {
            Debug.Assert(pose != null, "IK pose is null.", this);
            handle = null;
            var entries = pose.Entries;
            int usedLimbs = 0;
            foreach (var entry in entries)
            {
                int limbIndex = (int)entry.Limb;
                int limbBit = 1 << limbIndex;
                Debug.Assert((usedLimbs & limbBit) == 0, $"{pose.name} drives {entry.Limb} more than once.", pose);
                usedLimbs |= limbBit;

                var owner = _owners[limbIndex];
                if (entry.Target == null || _frames[limbIndex] == null || (owner != null && owner.Priority >= priority))
                {
                    return false;
                }
            }

            foreach (var entry in entries)
            {
                _owners[(int)entry.Limb]?.Release();
            }

            handle = new IKPoseHandle(this, pose, priority);
            for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
            {
                int limbIndex = (int)entries[entryIndex].Limb;
                _owners[limbIndex] = handle;
                _entryIndices[limbIndex] = entryIndex;
            }

            return true;
        }

        public bool IsDriving(AvatarIKGoal limb)
        {
            return _owners[(int)limb] != null;
        }

        public LimbFrame GetFrame(AvatarIKGoal limb)
        {
            return _frames[(int)limb];
        }

        public bool CanReach(AvatarIKGoal limb, Vector3 point, float extension, float maxLeanAngle, float maxFacingAngle)
        {
            var frame = _frames[(int)limb];
            if (frame == null)
            {
                return false;
            }

            Vector3 shoulder = frame.RootBone.position;
            if (_leanPivot != null)
            {
                shoulder = RotateAroundPivot(shoulder, Quaternion.Inverse(_appliedLean));
            }

            var root = Root;
            Vector3 toPoint = Vector3.ProjectOnPlane(point - shoulder, root.up);
            if (toPoint.sqrMagnitude >= MinFacingSqrDistance && Vector3.Angle(root.forward, toPoint) > maxFacingAngle)
            {
                return false;
            }

            if (_leanPivot != null && maxLeanAngle > 0f)
            {
                shoulder = RotateAroundPivot(shoulder, GetLeanRotation(shoulder, point, maxLeanAngle));
            }

            return Vector3.Distance(shoulder, point) <= frame.Reach * extension;
        }

        public Vector3 GetHintOffset(AvatarIKGoal limb)
        {
            return limb switch
            {
                AvatarIKGoal.LeftHand => leftHandHint,
                AvatarIKGoal.RightHand => rightHandHint,
                AvatarIKGoal.LeftFoot => leftFootHint,
                _ => rightFootHint,
            };
        }

        internal void Release(IKPoseHandle handle)
        {
            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                if (_owners[limbIndex] == handle)
                {
                    _owners[limbIndex] = null;
                }
            }
        }

        private void Awake()
        {
            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                var limb = (AvatarIKGoal)limbIndex;
                if (LimbFrame.TryCreate(animator, limb, out var frame))
                {
                    _frames[limbIndex] = frame;
                }
                else
                {
                    Debug.LogError($"{limb} bones are missing, its IK is disabled.", this);
                }
            }

            _leanPivot = animator.GetBoneTransform(HumanBodyBones.Spine);
            Debug.Assert(_leanPivot != null, $"{name}: spine bone is missing, poses cannot lean.", this);
        }

        private void LateUpdate()
        {
            LeanTowardTargets();
            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                var handle = _owners[limbIndex];
                if (handle == null)
                {
                    continue;
                }

                int entryIndex = _entryIndices[limbIndex];
                var frame = _frames[limbIndex];
                var goal = handle.EvaluateGoal(entryIndex, frame, GetHintOffset((AvatarIKGoal)limbIndex));
                var entry = handle.Pose.Entries[entryIndex];
                IKLimbSolver.Solve(frame, goal, entry.HandPose, entry.WrapSurface, entry.Anchor);
            }
        }

        private void LeanTowardTargets()
        {
            _appliedLean = Quaternion.identity;
            if (_leanPivot == null)
            {
                return;
            }

            foreach (var limb in LeanLimbs)
            {
                int limbIndex = (int)limb;
                var handle = _owners[limbIndex];
                if (handle == null || handle.Pose.MaxLeanAngle <= 0f)
                {
                    continue;
                }

                var frame = _frames[limbIndex];
                var goal = handle.EvaluateGoal(_entryIndices[limbIndex], frame, GetHintOffset(limb));
                float leanAngle = FindLeanAngle(frame, goal.Position, handle.Pose.MaxLeanAngle) * goal.Weight;
                if (leanAngle <= 0f)
                {
                    continue;
                }

                Quaternion lean = GetLeanRotation(frame.RootBone.position, goal.Position, leanAngle);
                _leanPivot.rotation = lean * _leanPivot.rotation;
                _appliedLean = lean * _appliedLean;
            }
        }

        private float FindLeanAngle(LimbFrame frame, Vector3 target, float maxLeanAngle)
        {
            Vector3 shoulder = frame.RootBone.position;
            float comfortableReach = frame.Reach * leanStartExtension;
            if (Vector3.Distance(shoulder, target) <= comfortableReach)
            {
                return 0f;
            }

            float low = 0f;
            float high = maxLeanAngle;
            if (Vector3.Distance(RotateAroundPivot(shoulder, GetLeanRotation(shoulder, target, high)), target) > comfortableReach)
            {
                return high;
            }

            for (int step = 0; step < LeanSearchSteps; step++)
            {
                float middle = (low + high) * 0.5f;
                bool isComfortable = Vector3.Distance(RotateAroundPivot(shoulder, GetLeanRotation(shoulder, target, middle)), target) <= comfortableReach;
                if (isComfortable)
                {
                    high = middle;
                }
                else
                {
                    low = middle;
                }
            }

            return high;
        }

        private Quaternion GetLeanRotation(Vector3 shoulder, Vector3 target, float maxAngle)
        {
            Vector3 pivot = _leanPivot.position;
            Vector3 toShoulder = shoulder - pivot;
            Vector3 toTarget = target - pivot;
            Vector3 axis = Vector3.Cross(toShoulder, toTarget);
            if (axis.sqrMagnitude < MinLeanAxisSqrMagnitude)
            {
                return Quaternion.identity;
            }

            return Quaternion.AngleAxis(Mathf.Min(maxAngle, Vector3.Angle(toShoulder, toTarget)), axis);
        }

        private Vector3 RotateAroundPivot(Vector3 point, Quaternion rotation)
        {
            Vector3 pivot = _leanPivot.position;
            return pivot + rotation * (point - pivot);
        }

        private void OnDestroy()
        {
            for (int limbIndex = 0; limbIndex < LimbCount; limbIndex++)
            {
                _owners[limbIndex]?.Release();
            }
        }
    }
}
