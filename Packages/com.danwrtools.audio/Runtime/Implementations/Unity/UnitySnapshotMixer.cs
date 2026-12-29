using System.Collections.Generic;
using UnityEngine.Audio;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class UnitySnapshotMixer
    {
        private const float EqualWeight = 1f;

        private readonly Dictionary<int, AudioSnapshot> _activeSnapshots = new();
        private readonly List<AudioMixerSnapshot> _blendSnapshots = new();

        public void Push(int id, AudioSnapshot snapshot, float fadeSeconds)
        {
            _activeSnapshots.Add(id, snapshot);
            Apply(snapshot, fadeSeconds);
        }

        public void Release(int id, float fadeSeconds)
        {
            if (_activeSnapshots.Remove(id, out var snapshot))
            {
                Apply(snapshot, fadeSeconds);
            }
        }

        private void Apply(AudioSnapshot changedSnapshot, float fadeSeconds)
        {
            var mixer = changedSnapshot.MixerSnapshot.audioMixer;
            _blendSnapshots.Clear();
            foreach (var snapshot in _activeSnapshots.Values)
            {
                var mixerSnapshot = snapshot.MixerSnapshot;
                if (mixerSnapshot && mixerSnapshot.audioMixer == mixer && !_blendSnapshots.Contains(mixerSnapshot))
                {
                    _blendSnapshots.Add(mixerSnapshot);
                }
            }

            if (_blendSnapshots.Count == 0)
            {
                changedSnapshot.BaseSnapshot.TransitionTo(fadeSeconds);
                return;
            }

            var weights = new float[_blendSnapshots.Count];
            for (int index = 0; index < weights.Length; index++)
            {
                weights[index] = EqualWeight;
            }

            mixer.TransitionToSnapshots(_blendSnapshots.ToArray(), weights, fadeSeconds);
        }
    }
}
