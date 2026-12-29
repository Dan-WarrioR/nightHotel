using System;
using System.Collections.Generic;
using UnityEngine;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class UnityMusicPlayer
    {
        private sealed class Request
        {
            public int Id;
            public MusicTrack Track;
            public MusicPriority Priority;
        }

        private const double ScheduleDelaySeconds = 0.1;

        private readonly Func<SoundEvent, double, float, SoundHandle> _playLayer;
        private readonly List<Request> _requests = new();
        private readonly List<SoundHandle> _layers = new();
        private MusicTrack _currentTrack;

        public UnityMusicPlayer(Func<SoundEvent, double, float, SoundHandle> playLayer)
        {
            _playLayer = playLayer;
        }

        public void Add(int id, MusicTrack track, MusicPriority priority, float fadeSeconds)
        {
            _requests.Add(new Request
            {
                Id = id,
                Track = track,
                Priority = priority,
            });
            Refresh(fadeSeconds);
        }

        public void Remove(int id, float fadeSeconds)
        {
            int index = _requests.FindIndex(request => request.Id == id);
            if (index < 0)
            {
                return;
            }

            _requests.RemoveAt(index);
            Refresh(fadeSeconds);
        }

        private void Refresh(float fadeSeconds)
        {
            var track = FindTopTrack();
            if (track == _currentTrack)
            {
                return;
            }

            foreach (var layer in _layers)
            {
                layer.Stop(fadeSeconds);
            }

            _layers.Clear();
            _currentTrack = track;
            if (!track)
            {
                return;
            }

            double startDspTime = AudioSettings.dspTime + ScheduleDelaySeconds;
            foreach (var layer in track.Layers)
            {
                if (!layer)
                {
                    Debug.LogError($"{track.name} has an empty music layer.", track);
                    continue;
                }

                var handle = _playLayer(layer, startDspTime, fadeSeconds);
                if (handle.IsValid)
                {
                    _layers.Add(handle);
                }
            }
        }

        private MusicTrack FindTopTrack()
        {
            Request top = null;
            foreach (var request in _requests)
            {
                if (top == null || request.Priority >= top.Priority)
                {
                    top = request;
                }
            }

            return top != null ? top.Track : null;
        }
    }
}
