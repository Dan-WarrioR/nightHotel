using System;
using System.Collections.Generic;
using DanWRTools.Audio;
using NightHotel.GameData.Tags;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.GameData.Audio
{
    [CreateAssetMenu(fileName = "AudioTagReactions", menuName = "Night Hotel/Audio Tag Reactions")]
    public sealed class AudioTagReactions : ScriptableObject
    {
        [Serializable]
        public sealed class MusicReaction
        {
            [SerializeField, Required] private GameTagSo requestTag;
            [SerializeField, Required] private GameTagSo releaseTag;
            [SerializeField, Required] private MusicTrack track;
            [SerializeField] private MusicPriority priority = MusicPriority.Event;
            [SerializeField, Range(0f, 10f)] private float fadeSeconds = 2f;

            public GameTagSo RequestTag => requestTag;

            public GameTagSo ReleaseTag => releaseTag;

            public MusicTrack Track => track;

            public MusicPriority Priority => priority;

            public float FadeSeconds => fadeSeconds;
        }

        [Serializable]
        public sealed class SnapshotReaction
        {
            [SerializeField, Required] private GameTagSo pushTag;
            [SerializeField, Required] private GameTagSo releaseTag;
            [SerializeField, Required] private AudioSnapshot snapshot;
            [SerializeField, Range(0f, 10f)] private float fadeSeconds = 0.5f;

            public GameTagSo PushTag => pushTag;

            public GameTagSo ReleaseTag => releaseTag;

            public AudioSnapshot Snapshot => snapshot;

            public float FadeSeconds => fadeSeconds;
        }

        [Serializable]
        public sealed class SoundReaction
        {
            [SerializeField, Required] private GameTagSo tag;
            [SerializeField, Required] private SoundEvent sound;

            public GameTagSo Tag => tag;

            public SoundEvent Sound => sound;
        }

        [Serializable]
        public sealed class ParameterReaction
        {
            [SerializeField, Required] private GameTagSo tag;
            [SerializeField, Required] private AudioParameter parameter;

            public GameTagSo Tag => tag;

            public AudioParameter Parameter => parameter;
        }

        [SerializeField] private List<MusicReaction> music = new();
        [SerializeField] private List<SnapshotReaction> snapshots = new();
        [SerializeField] private List<SoundReaction> sounds = new();
        [SerializeField] private List<ParameterReaction> parameters = new();

        public IReadOnlyList<MusicReaction> Music => music;

        public IReadOnlyList<SnapshotReaction> Snapshots => snapshots;

        public IReadOnlyList<SoundReaction> Sounds => sounds;

        public IReadOnlyList<ParameterReaction> Parameters => parameters;
    }
}
