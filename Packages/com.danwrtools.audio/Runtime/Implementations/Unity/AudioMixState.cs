using System.Collections.Generic;
using UnityEngine;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class AudioMixState
    {
        private const float FullVolume = 1f;

        private readonly Dictionary<AudioParameter, float> _parameterTargets = new();
        private readonly Dictionary<AudioParameter, float> _parameterValues = new();
        private readonly List<AudioParameter> _seekingParameters = new();
        private readonly Dictionary<AudioBus, float> _busVolumes = new();

        public float GetParameterTarget(AudioParameter parameter)
        {
            Debug.Assert(parameter, "Cannot read a missing audio parameter.");
            return _parameterTargets.TryGetValue(parameter, out float target) ? target : parameter.DefaultValue;
        }

        public float GetParameterValue(AudioParameter parameter)
        {
            Debug.Assert(parameter, "Cannot read a missing audio parameter.");
            return _parameterValues.TryGetValue(parameter, out float value) ? value : parameter.DefaultValue;
        }

        public bool SetGlobalParameter(AudioParameter parameter, float value)
        {
            Debug.Assert(parameter, "Cannot set a missing audio parameter.");
            float target = parameter.Clamp(value);
            _parameterTargets[parameter] = target;
            if (parameter.SeekSpeed <= 0f)
            {
                _parameterValues[parameter] = target;
                _seekingParameters.Remove(parameter);
                return true;
            }

            if (!_seekingParameters.Contains(parameter))
            {
                _seekingParameters.Add(parameter);
            }

            return false;
        }

        public void SeekParameters(float deltaTime, List<AudioParameter> changedParameters)
        {
            for (int index = _seekingParameters.Count - 1; index >= 0; index--)
            {
                var parameter = _seekingParameters[index];
                float target = GetParameterTarget(parameter);
                float value = Mathf.MoveTowards(GetParameterValue(parameter), target, parameter.SeekSpeed * deltaTime);
                _parameterValues[parameter] = value;
                changedParameters.Add(parameter);
                if (Mathf.Approximately(value, target))
                {
                    _parameterValues[parameter] = target;
                    _seekingParameters.RemoveAt(index);
                }
            }
        }

        public float GetBusVolume(AudioBus bus)
        {
            Debug.Assert(bus, "Cannot read the volume of a missing audio bus.");
            return _busVolumes.TryGetValue(bus, out float volume) ? volume : FullVolume;
        }

        public void SetBusVolume(AudioBus bus, float volume)
        {
            Debug.Assert(bus, "Cannot set the volume of a missing audio bus.");
            _busVolumes[bus] = Mathf.Clamp01(volume);
        }

        public float GetEffectiveBusVolume(AudioBus bus)
        {
            float volume = FullVolume;
            for (var current = bus; current; current = current.Parent)
            {
                if (_busVolumes.TryGetValue(current, out float busVolume))
                {
                    volume *= busVolume;
                }
            }

            return volume;
        }
    }
}
