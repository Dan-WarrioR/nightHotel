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

        private readonly AudioSourcePool _pool = new();
        private readonly AudioMixState _mix = new();
        private readonly Dictionary<int, UnityVoice> _voices = new();
        private readonly Dictionary<SoundEvent, SoundEventState> _eventStates = new();
        private readonly List<UnityVoice> _finishedVoices = new();
        private int _nextId = 1;
        private bool _isDisposed;

        public SoundHandle Play(SoundEvent soundEvent)
        {
            if (soundEvent && soundEvent.Is3D)
            {
                Debug.LogWarning($"{soundEvent.name} is 3D but was played without a position; it plays at the world origin.", soundEvent);
            }

            return Start(soundEvent, Vector3.zero, null);
        }

        public SoundHandle Play(SoundEvent soundEvent, Vector3 position)
        {
            return Start(soundEvent, position, null);
        }

        public SoundHandle Play(SoundEvent soundEvent, Transform target)
        {
            if (!target)
            {
                Debug.LogError($"Cannot play {(soundEvent ? soundEvent.name : "a sound event")} on a missing target.", soundEvent);
                return SoundHandle.Invalid;
            }

            return Start(soundEvent, target.position, target);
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

            return _mix.GetGlobalParameter(parameter);
        }

        public void SetGlobalParameter(AudioParameter parameter, float value)
        {
            if (!parameter)
            {
                Debug.LogError("Cannot set a missing audio parameter.");
                return;
            }

            _mix.SetGlobalParameter(parameter, value);
            foreach (var voice in _voices.Values)
            {
                if (voice.Event.UsesParameter(parameter))
                {
                    voice.ApplyMix();
                }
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

        public void LateTick()
        {
            float deltaTime = Time.unscaledDeltaTime;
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
        }

        private SoundHandle Start(SoundEvent soundEvent, Vector3 position, Transform target)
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
            voice.Play();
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
