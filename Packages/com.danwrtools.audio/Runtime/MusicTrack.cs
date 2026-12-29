using System.Collections.Generic;
using UnityEngine;

namespace DanWRTools.Audio
{
    [CreateAssetMenu(menuName = "DanWR Tools/Audio/Music Track", fileName = "MusicTrack")]
    public sealed class MusicTrack : ScriptableObject
    {
        [SerializeField] private List<SoundEvent> layers = new();

        public IReadOnlyList<SoundEvent> Layers => layers;

        private void OnValidate()
        {
            foreach (var layer in layers)
            {
                if (layer && layer.Is3D)
                {
                    Debug.LogWarning($"{name}: music layer {layer.name} is 3D; music layers play without a position.", this);
                }
            }
        }
    }
}
