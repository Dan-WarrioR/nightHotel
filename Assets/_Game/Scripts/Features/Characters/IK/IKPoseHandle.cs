using System;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Poses;
using NightHotel.Features.Characters.IK.Solver;
using PrimeTween;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    public sealed class IKPoseHandle
    {
        public IKPose Pose { get; }
        public IKPriority Priority { get; }
        public float Weight { get; private set; }
        public float Grip { get; private set; }
        public bool IsReleased => _lifetime.IsCancellationRequested;
        public CancellationToken Token => _lifetime.Token;

        private readonly CharacterIK _characterIK;
        private readonly IKTarget[] _targets;
        private readonly CancellationTokenSource _lifetime = new();
        private Tween _weightTween;
        private Tween _gripTween;

        internal IKPoseHandle(CharacterIK characterIK, IKPose pose, IKPriority priority)
        {
            Debug.Assert(characterIK != null && pose != null, "IK pose handle needs a character and a pose.");
            _characterIK = characterIK;
            Pose = pose;
            Priority = priority;
            _targets = new IKTarget[pose.Entries.Count];
            for (int entryIndex = 0; entryIndex < _targets.Length; entryIndex++)
            {
                _targets[entryIndex] = IKTarget.At(pose.Entries[entryIndex].Target);
            }
        }

        public void SetTarget(int entryIndex, IKTarget target)
        {
            Debug.Assert(entryIndex >= 0 && entryIndex < _targets.Length && target.IsValid, $"IK pose entry {entryIndex} or its target is invalid.");
            _targets[entryIndex] = target;
        }

        public void Pin()
        {
            for (int entryIndex = 0; entryIndex < _targets.Length; entryIndex++)
            {
                _targets[entryIndex] = _targets[entryIndex].RelativeTo(_characterIK.Root);
            }
        }

        public void SetWeight(float weight, float grip)
        {
            StopTween(ref _weightTween);
            StopTween(ref _gripTween);
            Weight = Mathf.Clamp01(weight);
            Grip = Mathf.Clamp01(grip);
        }

        public UniTask BlendInAsync(CancellationToken cancellationToken)
        {
            return BlendAsync(1f, Pose.BlendIn, cancellationToken);
        }

        public UniTask BlendOutAsync(CancellationToken cancellationToken)
        {
            return BlendAsync(0f, Pose.BlendOut, cancellationToken);
        }

        public UniTask BlendAsync(float weight, IKBlendSettings settings, CancellationToken cancellationToken)
        {
            StopTween(ref _weightTween);
            _weightTween = Tween.Custom(this, Weight, weight, settings.Duration, (handle, value) => handle.Weight = Mathf.Clamp01(value), settings.Ease);
            return PlayAsync(_weightTween, cancellationToken);
        }

        public UniTask GripAsync(float grip, IKBlendSettings settings, CancellationToken cancellationToken)
        {
            StopTween(ref _gripTween);
            _gripTween = Tween.Custom(this, Grip, grip, settings.Duration, (handle, value) => handle.Grip = Mathf.Clamp01(value), settings.Ease);
            return PlayAsync(_gripTween, cancellationToken);
        }

        public void Release()
        {
            if (IsReleased)
            {
                return;
            }

            _lifetime.Cancel();
            StopTween(ref _weightTween);
            StopTween(ref _gripTween);
            Weight = 0f;
            Grip = 0f;
            _characterIK.Release(this);
        }

        internal IKGoal EvaluateGoal(int entryIndex, LimbFrame frame, Vector3 hintOffset)
        {
            return Pose.Entries[entryIndex].Evaluate(_targets[entryIndex], new IKGoalContext(frame, Pose), hintOffset, Weight, Grip);
        }

        private async UniTask PlayAsync(Tween tween, CancellationToken cancellationToken)
        {
            try
            {
                await tween.ToUniTask().AttachExternalCancellation(cancellationToken).AttachExternalCancellation(Token);
            }
            catch (OperationCanceledException)
            {
                if (tween.isAlive)
                {
                    tween.Stop();
                }

                throw;
            }
        }

        private static void StopTween(ref Tween tween)
        {
            if (tween.isAlive)
            {
                tween.Stop();
            }

            tween = default;
        }
    }
}
