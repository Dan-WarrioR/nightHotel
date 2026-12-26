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

        [SerializeField, Required, FoldoutGroup("References")] private Animator animator;
        [SerializeField, BoxGroup("Default Hints")] private Vector3 leftHandHint = new(-0.15f, -0.25f, 0f);
        [SerializeField, BoxGroup("Default Hints")] private Vector3 rightHandHint = new(0.15f, -0.25f, 0f);
        [SerializeField, BoxGroup("Default Hints")] private Vector3 leftFootHint = new(0f, 0f, 0.3f);
        [SerializeField, BoxGroup("Default Hints")] private Vector3 rightFootHint = new(0f, 0f, 0.3f);

        public Transform Root => animator.transform;

        private readonly LimbFrame[] _frames = new LimbFrame[LimbCount];
        private readonly IKPoseHandle[] _owners = new IKPoseHandle[LimbCount];
        private readonly int[] _entryIndices = new int[LimbCount];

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
        }

        private void LateUpdate()
        {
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
                IKLimbSolver.Solve(frame, goal, entry.HandPose, entry.WrapSurface);
            }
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
