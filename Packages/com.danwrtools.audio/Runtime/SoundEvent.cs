using System.Collections.Generic;
using UnityEngine;

namespace DanWRTools.Audio
{
    [CreateAssetMenu(menuName = "DanWR Tools/Audio/Sound Event", fileName = "SoundEvent")]
    public sealed class SoundEvent : ScriptableObject
    {
        private const int DefaultPriority = 128;
        private const int LowestPriority = 256;

        [Header("Clips")]
        [SerializeField] private AudioClip[] clips = System.Array.Empty<AudioClip>();
        [SerializeField] private ClipSelectionMode clipSelection = ClipSelectionMode.RandomNoRepeat;
        [SerializeField] private bool loop;

        [Header("Mix")]
        [SerializeField] private AudioBus bus;
        [SerializeField, Range(0f, 1f)] private float volume = 1f;
        [SerializeField, Range(0f, 1f)] private float volumeVariation;
        [SerializeField, Range(0.1f, 3f)] private float pitch = 1f;
        [SerializeField, Range(0f, 0.5f)] private float pitchVariation;
        [SerializeField, Range(0, LowestPriority)] private int priority = DefaultPriority;

        [Header("Spatial")]
        [SerializeField] private bool is3D = true;
        [SerializeField] private float minDistance = 1f;
        [SerializeField] private float maxDistance = 20f;
        [SerializeField] private AudioRolloffMode rolloff = AudioRolloffMode.Logarithmic;

        [Header("Limits")]
        [SerializeField] private int maxInstances;
        [SerializeField] private float cooldown;

        [Header("Parameters")]
        [SerializeField] private List<SoundParameterCurve> parameterCurves = new();

        public IReadOnlyList<AudioClip> Clips => clips;

        public ClipSelectionMode ClipSelection => clipSelection;

        public bool Loop => loop;

        public AudioBus Bus => bus;

        public float Volume => volume;

        public float VolumeVariation => volumeVariation;

        public float Pitch => pitch;

        public float PitchVariation => pitchVariation;

        public int Priority => priority;

        public bool Is3D => is3D;

        public float MinDistance => minDistance;

        public float MaxDistance => maxDistance;

        public AudioRolloffMode Rolloff => rolloff;

        public int MaxInstances => maxInstances;

        public float Cooldown => cooldown;

        public IReadOnlyList<SoundParameterCurve> ParameterCurves => parameterCurves;

        private void OnValidate()
        {
            minDistance = Mathf.Max(0f, minDistance);
            maxDistance = Mathf.Max(minDistance, maxDistance);
            maxInstances = Mathf.Max(0, maxInstances);
            cooldown = Mathf.Max(0f, cooldown);
        }

        public bool UsesParameter(AudioParameter parameter)
        {
            foreach (var curve in parameterCurves)
            {
                if (curve.Parameter == parameter)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
