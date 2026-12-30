using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using UnityEngine;
using UnityEngine.Playables;

namespace NightHotel.Features.Characters.IK.Timeline
{
    public sealed class IKPoseMixerBehaviour : PlayableBehaviour
    {
        private IKPoseHandle _handle;

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (!Application.isPlaying || playerData is not CharacterIK characterIK || !characterIK)
            {
                return;
            }

            IKPoseBehaviour dominant = null;
            float dominantWeight = 0f;
            float totalWeight = 0f;
            int inputCount = playable.GetInputCount();
            for (int inputIndex = 0; inputIndex < inputCount; inputIndex++)
            {
                float inputWeight = playable.GetInputWeight(inputIndex);
                var behaviour = GetBehaviour(playable, inputIndex);
                if (inputWeight <= 0f || !behaviour.Pose)
                {
                    continue;
                }

                totalWeight += inputWeight;
                if (inputWeight > dominantWeight)
                {
                    dominantWeight = inputWeight;
                    dominant = behaviour;
                }
            }

            if (dominant == null)
            {
                ReleaseHandle();
                return;
            }

            if (_handle == null || _handle.IsReleased || _handle.Pose != dominant.Pose)
            {
                ReleaseHandle();
                if (!characterIK.TryPlay(dominant.Pose, IKPriority.Cutscene, out _handle))
                {
                    _handle = null;
                    return;
                }
            }

            ApplyBlendedTargets(playable, characterIK.Root, totalWeight);
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            ReleaseHandle();
        }

        private void ApplyBlendedTargets(Playable playable, Transform root, float totalWeight)
        {
            var entries = _handle.Pose.Entries;
            int inputCount = playable.GetInputCount();
            float blendedGrip = 0f;
            for (int entryIndex = 0; entryIndex < entries.Count; entryIndex++)
            {
                var limb = entries[entryIndex].Limb;
                Vector3 position = Vector3.zero;
                Quaternion rotation = Quaternion.identity;
                float accumulatedWeight = 0f;
                for (int inputIndex = 0; inputIndex < inputCount; inputIndex++)
                {
                    float inputWeight = playable.GetInputWeight(inputIndex);
                    var behaviour = GetBehaviour(playable, inputIndex);
                    if (inputWeight <= 0f || !behaviour.Pose || !TryFindTarget(behaviour.Pose, limb, out var target))
                    {
                        continue;
                    }

                    accumulatedWeight += inputWeight;
                    float share = inputWeight / accumulatedWeight;
                    position = Vector3.Lerp(position, target.position, share);
                    rotation = Quaternion.Slerp(rotation, target.rotation, share);
                    if (entryIndex == 0)
                    {
                        blendedGrip += behaviour.Grip * inputWeight;
                    }
                }

                if (accumulatedWeight > 0f)
                {
                    _handle.SetTarget(entryIndex, IKTarget.InSpace(root, root.InverseTransformPoint(position), Quaternion.Inverse(root.rotation) * rotation));
                }
            }

            _handle.SetWeight(Mathf.Clamp01(totalWeight), blendedGrip / totalWeight);
        }

        private void ReleaseHandle()
        {
            if (_handle != null)
            {
                _handle.Release();
                _handle = null;
            }
        }

        private static IKPoseBehaviour GetBehaviour(Playable playable, int inputIndex)
        {
            return ((ScriptPlayable<IKPoseBehaviour>)playable.GetInput(inputIndex)).GetBehaviour();
        }

        private static bool TryFindTarget(IKPose pose, AvatarIKGoal limb, out Transform target)
        {
            foreach (var entry in pose.Entries)
            {
                if (entry.Limb == limb && entry.Target)
                {
                    target = entry.Target;
                    return true;
                }
            }

            target = null;
            return false;
        }
    }
}
