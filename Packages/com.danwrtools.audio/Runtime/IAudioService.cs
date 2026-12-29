using UnityEngine;

namespace DanWRTools.Audio
{
    public interface IAudioService
    {
        public SoundHandle Play(SoundEvent soundEvent, float fadeInSeconds = 0f);

        public SoundHandle Play(SoundEvent soundEvent, Vector3 position, float fadeInSeconds = 0f);

        public SoundHandle Play(SoundEvent soundEvent, Transform target, float fadeInSeconds = 0f);

        public bool IsPlaying(SoundHandle handle);

        public void Stop(SoundHandle handle, float fadeOutSeconds = 0f);

        public void SetVolume(SoundHandle handle, float volume);

        public void SetParameter(SoundHandle handle, AudioParameter parameter, float value);

        public float GetGlobalParameter(AudioParameter parameter);

        public void SetGlobalParameter(AudioParameter parameter, float value);

        public float GetBusVolume(AudioBus bus);

        public void SetBusVolume(AudioBus bus, float volume);

        public MusicHandle RequestMusic(MusicTrack track, MusicPriority priority, float fadeSeconds = 0f);

        public void ReleaseMusic(MusicHandle handle, float fadeSeconds = 0f);

        public SnapshotHandle PushSnapshot(AudioSnapshot snapshot, float fadeSeconds = 0f);

        public void ReleaseSnapshot(SnapshotHandle handle, float fadeSeconds = 0f);

        public void AddListenerTarget(Transform target);

        public void RemoveListenerTarget(Transform target);
    }
}
