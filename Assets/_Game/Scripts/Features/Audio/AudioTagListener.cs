using System;
using System.Collections.Generic;
using DanWRTools.Audio;
using NightHotel.GameData.Audio;
using NightHotel.GameData.Tags;
using UnityEngine;
using VContainer.Unity;

namespace NightHotel.Features.Audio
{
    public sealed class AudioTagListener : IStartable, IDisposable
    {
        private readonly IAudioService _audioService;
        private readonly AudioTagReactions _reactions;
        private readonly GameTagEventBusAsset _eventBus;
        private readonly List<(GameTag Tag, Action Callback)> _subscriptions = new();
        private readonly List<(GameTag Tag, Action<float> Callback)> _valueSubscriptions = new();

        public AudioTagListener(IAudioService audioService, AudioTagReactions reactions, GameTagEventBusAsset eventBus)
        {
            _audioService = audioService;
            _reactions = reactions;
            _eventBus = eventBus;
        }

        public void Start()
        {
            foreach (var reaction in _reactions.Music)
            {
                BindMusic(reaction);
            }

            foreach (var reaction in _reactions.Snapshots)
            {
                BindSnapshot(reaction);
            }

            foreach (var reaction in _reactions.Sounds)
            {
                var sound = reaction.Sound;
                Subscribe(reaction.Tag, () => _audioService.Play(sound));
            }

            foreach (var reaction in _reactions.Parameters)
            {
                var parameter = reaction.Parameter;
                if (!reaction.Tag)
                {
                    Debug.LogError($"{_reactions.name}: a parameter reaction has no tag.", _reactions);
                    continue;
                }

                Action<float> callback = value => _audioService.SetGlobalParameter(parameter, value);
                _eventBus.AddListener(reaction.Tag, callback);
                _valueSubscriptions.Add((reaction.Tag, callback));
            }
        }

        public void Dispose()
        {
            foreach (var (tag, callback) in _subscriptions)
            {
                _eventBus.RemoveListener(tag, callback);
            }

            foreach (var (tag, callback) in _valueSubscriptions)
            {
                _eventBus.RemoveListener(tag, callback);
            }

            _subscriptions.Clear();
            _valueSubscriptions.Clear();
        }

        private void BindMusic(AudioTagReactions.MusicReaction reaction)
        {
            var handle = MusicHandle.Invalid;
            Subscribe(reaction.RequestTag, () =>
            {
                if (!handle.IsValid)
                {
                    handle = _audioService.RequestMusic(reaction.Track, reaction.Priority, reaction.FadeSeconds);
                }
            });
            Subscribe(reaction.ReleaseTag, () =>
            {
                handle.Release(reaction.FadeSeconds);
                handle = MusicHandle.Invalid;
            });
        }

        private void BindSnapshot(AudioTagReactions.SnapshotReaction reaction)
        {
            var handle = SnapshotHandle.Invalid;
            Subscribe(reaction.PushTag, () =>
            {
                if (!handle.IsValid)
                {
                    handle = _audioService.PushSnapshot(reaction.Snapshot, reaction.FadeSeconds);
                }
            });
            Subscribe(reaction.ReleaseTag, () =>
            {
                handle.Release(reaction.FadeSeconds);
                handle = SnapshotHandle.Invalid;
            });
        }

        private void Subscribe(GameTagSo tag, Action callback)
        {
            if (!tag)
            {
                Debug.LogError($"{_reactions.name}: a reaction has no tag.", _reactions);
                return;
            }

            _eventBus.AddListener(tag, callback);
            _subscriptions.Add((tag, callback));
        }
    }
}
