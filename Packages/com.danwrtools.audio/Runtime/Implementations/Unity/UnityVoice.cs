using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Audio;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class UnityVoice
    {
        private const float MinPitch = 0.01f;
        private const float NoSpatialBlend = 0f;
        private const float FullSpatialBlend = 1f;
        private const float NoDoppler = 0f;
        private const float FullFade = 1f;

        private readonly AudioMixState _mix;
        private readonly Transform _target;
        private readonly float _baseVolume;
        private readonly float _basePitch;
        private bool _followsTarget;
        private float _volume = 1f;
        private float _fade = FullFade;
        private float _fadeTarget = FullFade;
        private float _fadeSpeed;
        private Dictionary<AudioParameter, float> _localParameters;

        public UnityVoice(int id, SoundEvent soundEvent, SoundEventState state, AudioSource source, AudioClip clip, Vector3 position,
            Transform target, AudioMixState mix)
        {
            Debug.Assert(soundEvent && source && clip, "A voice needs a sound event, a source and a clip.");
            Id = id;
            Event = soundEvent;
            State = state;
            Source = source;
            _mix = mix;
            _target = target;
            _followsTarget = target;
            _baseVolume = soundEvent.Volume * (1f - Random.Range(0f, soundEvent.VolumeVariation));
            _basePitch = soundEvent.Pitch * (1f + Random.Range(-soundEvent.PitchVariation, soundEvent.PitchVariation));
            Configure(clip, position);
        }

        public int Id { get; }

        public SoundEvent Event { get; }

        public SoundEventState State { get; }

        public AudioSource Source { get; }

        public bool IsStopping { get; private set; }

        public void Play(double scheduledDspTime, float fadeInSeconds)
        {
            if (fadeInSeconds > 0f)
            {
                _fade = 0f;
                _fadeSpeed = FullFade / fadeInSeconds;
            }

            ApplyMix();
            if (scheduledDspTime > AudioSettings.dspTime)
            {
                Source.PlayScheduled(scheduledDspTime);
            }
            else
            {
                Source.Play();
            }
        }

        public bool TryFadeOut(float fadeOutSeconds)
        {
            if (fadeOutSeconds <= 0f || _fade <= 0f)
            {
                return false;
            }

            IsStopping = true;
            _fadeTarget = 0f;
            _fadeSpeed = _fade / fadeOutSeconds;
            return true;
        }

        public void SetVolume(float volume)
        {
            _volume = Mathf.Max(0f, volume);
            ApplyMix();
        }

        public void SetParameter(AudioParameter parameter, float value)
        {
            _localParameters ??= new Dictionary<AudioParameter, float>();
            _localParameters[parameter] = parameter.Clamp(value);
            if (Event.UsesParameter(parameter))
            {
                ApplyMix();
            }
        }

        public bool Update(float deltaTime)
        {
            if (!Source)
            {
                return true;
            }

            if (_followsTarget)
            {
                if (_target)
                {
                    Source.transform.position = _target.position;
                }
                else
                {
                    _followsTarget = false;
                    if (Event.Loop)
                    {
                        return true;
                    }
                }
            }

            if (_fade != _fadeTarget)
            {
                _fade = Mathf.MoveTowards(_fade, _fadeTarget, _fadeSpeed * deltaTime);
                if (IsStopping && _fade <= 0f)
                {
                    return true;
                }

                ApplyMix();
            }

            if (IsStopping)
            {
                return false;
            }

            return !Event.Loop && !Source.isPlaying && !AudioListener.pause;
        }

        public void ApplyMix()
        {
            if (!Source)
            {
                return;
            }

            float volume = _baseVolume * _volume * _fade * _mix.GetEffectiveBusVolume(Event.Bus);
            float pitch = _basePitch;
            foreach (var curve in Event.ParameterCurves)
            {
                var parameter = curve.Parameter;
                if (!parameter)
                {
                    continue;
                }

                float value = _localParameters != null && _localParameters.TryGetValue(parameter, out float localValue)
                    ? localValue
                    : _mix.GetParameterValue(parameter);
                volume *= curve.EvaluateVolume(value);
                pitch *= curve.EvaluatePitch(value);
            }

            Source.volume = Mathf.Clamp01(volume);
            Source.pitch = Mathf.Max(MinPitch, pitch);
        }

        private void Configure(AudioClip clip, Vector3 position)
        {
            Source.transform.position = position;
            Source.clip = clip;
            Source.loop = Event.Loop;
            Source.outputAudioMixerGroup = FindMixerGroup(Event.Bus);
            Source.priority = Event.Priority;
            Source.spatialBlend = Event.Is3D ? FullSpatialBlend : NoSpatialBlend;
            Source.minDistance = Event.MinDistance;
            Source.maxDistance = Event.MaxDistance;
            Source.rolloffMode = Event.Rolloff;
            Source.dopplerLevel = NoDoppler;
        }

        private static AudioMixerGroup FindMixerGroup(AudioBus bus)
        {
            for (var current = bus; current; current = current.Parent)
            {
                if (current.MixerGroup)
                {
                    return current.MixerGroup;
                }
            }

            return null;
        }
    }
}
