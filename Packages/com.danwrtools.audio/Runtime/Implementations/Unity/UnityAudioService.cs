using System;
using System.Collections.Generic;
using UnityEngine;
using VContainer.Unity;

namespace DanWRTools.Audio.Implementations.Unity
{
    public sealed class UnityAudioService : IAudioService, ILateTickable, IDisposable
    {
        private const int MaxVoices = 128;
        private const float FullVolume = 1f;
        private const double PlayImmediately = 0d;

        private readonly AudioSourcePool _pool = new();
        private readonly AudioMixState _mix = new();
        private readonly UnitySnapshotMixer _snapshots = new();
        private readonly UnityListener _listener = new();
        private readonly UnityMusicPlayer _music;
        private readonly Dictionary<int, UnityVoice> _voices = new();
        private readonly Dictionary<SoundEvent, SoundEventState> _eventStates = new();
        private readonly List<UnityVoice> _finishedVoices = new();
        private readonly List<AudioParameter> _changedParameters = new();
        private int _nextId = 1;
        private bool _isDisposed;

        public UnityAudioService()
        {
            _music = new UnityMusicPlayer(PlayMusicLayer);
        }

        public SoundHandle Play(SoundEvent soundEvent, float fadeInSeconds = 0f)
        {
            if (soundEvent && soundEvent.Is3D)
            {
                Debug.LogWarning($"{soundEvent.name} is 3D but was played without a position; it plays at the world origin.", soundEvent);
            }

            return Start(soundEvent, Vector3.zero, null, PlayImmediately, fadeInSeconds);
        }

        public SoundHandle Play(SoundEvent soundEvent, Vector3 position, float fadeInSeconds = 0f)
        {
            return Start(soundEvent, position, null, PlayImmediately, fadeInSeconds);
        }

        public SoundHandle Play(SoundEvent soundEvent, Transform target, float fadeInSeconds = 0f)
        {
            if (!target)
            {
                Debug.LogError($"Cannot play {(soundEvent ? soundEvent.name : "a sound event")} on a missing target.", soundEvent);
                return SoundHandle.Invalid;
            }

            return Start(soundEvent, target.position, target, PlayImmediately, fadeInSeconds);
        }

        public bool IsPlaying(SoundHandle handle)
        {
            return TryGetVoice(handle, out var voice) && !voice.IsStopping;
        }

        public void Stop(SoundHandle handle, float fadeOutSeconds = 0f)
        {
            if (TryGetVoice(handle, out var voice) && !voice.TryFadeOut(fadeOutSeconds))
            {
                Release(voice);
            }
        }

        public void SetVolume(SoundHandle handle, float volume)
        {
            if (TryGetVoice(handle, out var voice))
            {
                voice.SetVolume(volume);
            }
        }

        public void SetParameter(SoundHandle handle, AudioParameter parameter, float value)
        {
            if (!parameter)
            {
                Debug.LogError("Cannot set a missing audio parameter.");
                return;
            }

            if (TryGetVoice(handle, out var voice))
            {
                voice.SetParameter(parameter, value);
            }
        }

        public float GetGlobalParameter(AudioParameter parameter)
        {
            if (!parameter)
            {
                Debug.LogError("Cannot read a missing audio parameter.");
                return 0f;
            }

            return _mix.GetParameterTarget(parameter);
        }

        public void SetGlobalParameter(AudioParameter parameter, float value)
        {
            if (!parameter)
            {
                Debug.LogError("Cannot set a missing audio parameter.");
                return;
            }

            if (_mix.SetGlobalParameter(parameter, value))
            {
                ApplyParameter(parameter);
            }
        }

        public float GetBusVolume(AudioBus bus)
        {
            if (!bus)
            {
                Debug.LogError("Cannot read the volume of a missing audio bus.");
                return FullVolume;
            }

            return _mix.GetBusVolume(bus);
        }

        public void SetBusVolume(AudioBus bus, float volume)
        {
            if (!bus)
            {
                Debug.LogError("Cannot set the volume of a missing audio bus.");
                return;
            }

            _mix.SetBusVolume(bus, volume);
            foreach (var voice in _voices.Values)
            {
                voice.ApplyMix();
            }
        }

        public MusicHandle RequestMusic(MusicTrack track, MusicPriority priority, float fadeSeconds = 0f)
        {
            if (_isDisposed)
            {
                return MusicHandle.Invalid;
            }

            if (!track)
            {
                Debug.LogError("Cannot request a missing music track.");
                return MusicHandle.Invalid;
            }

            int id = _nextId++;
            _music.Add(id, track, priority, fadeSeconds);
            return new MusicHandle(this, id);
        }

        public void ReleaseMusic(MusicHandle handle, float fadeSeconds = 0f)
        {
            if (!_isDisposed && handle.IsValid)
            {
                _music.Remove(handle.Id, fadeSeconds);
            }
        }

        public SnapshotHandle PushSnapshot(AudioSnapshot snapshot, float fadeSeconds = 0f)
        {
            if (_isDisposed)
            {
                return SnapshotHandle.Invalid;
            }

            if (!snapshot || !snapshot.MixerSnapshot || !snapshot.BaseSnapshot)
            {
                Debug.LogError($"Cannot push {(snapshot ? snapshot.name : "a missing snapshot")}: it needs a mixer snapshot other than the start one.", snapshot);
                return SnapshotHandle.Invalid;
            }

            int id = _nextId++;
            _snapshots.Push(id, snapshot, fadeSeconds);
            return new SnapshotHandle(this, id);
        }

        public void ReleaseSnapshot(SnapshotHandle handle, float fadeSeconds = 0f)
        {
            if (!_isDisposed && handle.IsValid)
            {
                _snapshots.Release(handle.Id, fadeSeconds);
            }
        }

        public void AddListenerTarget(Transform target)
        {
            if (!target)
            {
                Debug.LogError("Cannot attach the audio listener to a missing target.");
                return;
            }

            if (!_isDisposed)
            {
                _listener.AddTarget(target);
            }
        }

        public void RemoveListenerTarget(Transform target)
        {
            if (!_isDisposed)
            {
                _listener.RemoveTarget(target);
            }
        }

        public void LateTick()
        {
            float deltaTime = Time.unscaledDeltaTime;
            _listener.Follow();
            _mix.SeekParameters(deltaTime, _changedParameters);
            foreach (var parameter in _changedParameters)
            {
                ApplyParameter(parameter);
            }

            _changedParameters.Clear();
            foreach (var voice in _voices.Values)
            {
                if (voice.Update(deltaTime))
                {
                    _finishedVoices.Add(voice);
                }
            }

            foreach (var voice in _finishedVoices)
            {
                Release(voice);
            }

            _finishedVoices.Clear();
        }

        public void Dispose()
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _voices.Clear();
            _pool.Dispose();
            _listener.Dispose();
        }

        private SoundHandle PlayMusicLayer(SoundEvent layer, double startDspTime, float fadeInSeconds)
        {
            return Start(layer, Vector3.zero, null, startDspTime, fadeInSeconds);
        }

        private void ApplyParameter(AudioParameter parameter)
        {
            foreach (var voice in _voices.Values)
            {
                if (voice.Event.UsesParameter(parameter))
                {
                    voice.ApplyMix();
                }
            }
        }

        private SoundHandle Start(SoundEvent soundEvent, Vector3 position, Transform target, double startDspTime, float fadeInSeconds)
        {
            if (_isDisposed)
            {
                return SoundHandle.Invalid;
            }

            if (!soundEvent)
            {
                Debug.LogError("Cannot play a missing sound event.");
                return SoundHandle.Invalid;
            }

            var state = GetEventState(soundEvent);
            float now = Time.unscaledTime;
            if (!state.CanStart(now))
            {
                return SoundHandle.Invalid;
            }

            if (_voices.Count >= MaxVoices)
            {
                Debug.LogWarning($"Audio voice limit ({MaxVoices}) reached; {soundEvent.name} was skipped.", soundEvent);
                return SoundHandle.Invalid;
            }

            var clip = state.PickClip();
            if (!clip)
            {
                Debug.LogWarning($"{soundEvent.name} has no clip to play.", soundEvent);
                return SoundHandle.Invalid;
            }

            var voice = new UnityVoice(_nextId++, soundEvent, state, _pool.Rent(), clip, position, target, _mix);
            state.MarkStarted(now);
            _voices.Add(voice.Id, voice);
            voice.Play(startDspTime, fadeInSeconds);
            return new SoundHandle(this, voice.Id);
        }

        private SoundEventState GetEventState(SoundEvent soundEvent)
        {
            if (!_eventStates.TryGetValue(soundEvent, out var state))
            {
                state = new SoundEventState(soundEvent);
                _eventStates.Add(soundEvent, state);
            }

            return state;
        }

        private bool TryGetVoice(SoundHandle handle, out UnityVoice voice)
        {
            voice = null;
            return handle.IsValid && _voices.TryGetValue(handle.Id, out voice);
        }

        private void Release(UnityVoice voice)
        {
            if (!_voices.Remove(voice.Id))
            {
                return;
            }

            voice.State.MarkFinished();
            _pool.Return(voice.Source);
        }
    }
}
