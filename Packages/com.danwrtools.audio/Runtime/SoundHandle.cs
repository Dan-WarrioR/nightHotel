using System;

namespace DanWRTools.Audio
{
    public readonly struct SoundHandle : IEquatable<SoundHandle>
    {
        public static SoundHandle Invalid => default;

        public int Id { get; }

        public bool IsValid => _service != null;

        public bool IsPlaying => IsValid && _service.IsPlaying(this);

        private readonly IAudioService _service;

        public SoundHandle(IAudioService service, int id)
        {
            _service = service;
            Id = id;
        }

        public void Stop(float fadeOutSeconds = 0f)
        {
            if (IsValid)
            {
                _service.Stop(this, fadeOutSeconds);
            }
        }

        public void SetVolume(float volume)
        {
            if (IsValid)
            {
                _service.SetVolume(this, volume);
            }
        }

        public void SetParameter(AudioParameter parameter, float value)
        {
            if (IsValid)
            {
                _service.SetParameter(this, parameter, value);
            }
        }

        public bool Equals(SoundHandle other)
        {
            return ReferenceEquals(_service, other._service) && Id == other.Id;
        }

        public override bool Equals(object obj)
        {
            return obj is SoundHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Id;
        }

        public static bool operator ==(SoundHandle left, SoundHandle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(SoundHandle left, SoundHandle right)
        {
            return !left.Equals(right);
        }
    }
}
