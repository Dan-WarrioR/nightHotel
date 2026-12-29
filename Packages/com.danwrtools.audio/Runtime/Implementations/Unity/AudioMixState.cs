using System.Collections.Generic;
using UnityEngine;

namespace DanWRTools.Audio.Implementations.Unity
{
    internal sealed class AudioMixState
    {
        private const float FullVolume = 1f;

        private readonly Dictionary<AudioParameter, float> _globalParameters = new();
        private readonly Dictionary<AudioBus, float> _busVolumes = new();

        public float GetGlobalParameter(AudioParameter parameter)
        {
            Debug.Assert(parameter, "Cannot read a missing audio parameter.");
            return _globalParameters.TryGetValue(parameter, out float value) ? value : parameter.DefaultValue;
        }

        public void SetGlobalParameter(AudioParameter parameter, float value)
        {
            Debug.Assert(parameter, "Cannot set a missing audio parameter.");
            _globalParameters[parameter] = parameter.Clamp(value);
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
