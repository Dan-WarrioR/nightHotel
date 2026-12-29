using UnityEngine;

namespace DanWRTools.Audio
{
    public interface IAudioService
    {
        public SoundHandle Play(SoundEvent soundEvent);

        public SoundHandle Play(SoundEvent soundEvent, Vector3 position);

        public SoundHandle Play(SoundEvent soundEvent, Transform target);

        public bool IsPlaying(SoundHandle handle);

        public void Stop(SoundHandle handle, float fadeOutSeconds = 0f);

        public void SetVolume(SoundHandle handle, float volume);

        public void SetParameter(SoundHandle handle, AudioParameter parameter, float value);

        public float GetGlobalParameter(AudioParameter parameter);

        public void SetGlobalParameter(AudioParameter parameter, float value);

        public float GetBusVolume(AudioBus bus);

        public void SetBusVolume(AudioBus bus, float volume);
    }
}
