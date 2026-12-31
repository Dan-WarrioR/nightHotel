using System;

namespace DanWRTools.Audio
{
    public readonly struct MusicHandle : IEquatable<MusicHandle>
    {
        public static MusicHandle Invalid => default;

        public int Id { get; }

        public bool IsValid => _service != null;

        private readonly IAudioService _service;

        public MusicHandle(IAudioService service, int id)
        {
            _service = service;
            Id = id;
        }

        public void Release(float fadeOutSeconds = 0f)
        {
            if (IsValid)
            {
                _service.ReleaseMusic(this, fadeOutSeconds);
            }
        }

        public bool Equals(MusicHandle other)
        {
            return ReferenceEquals(_service, other._service) && Id == other.Id;
        }

        public override bool Equals(object obj)
        {
            return obj is MusicHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Id;
        }

        public static bool operator ==(MusicHandle left, MusicHandle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(MusicHandle left, MusicHandle right)
        {
            return !left.Equals(right);
        }
    }
}
