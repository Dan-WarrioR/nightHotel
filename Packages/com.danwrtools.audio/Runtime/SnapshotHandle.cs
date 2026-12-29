using System;

namespace DanWRTools.Audio
{
    public readonly struct SnapshotHandle : IEquatable<SnapshotHandle>
    {
        private readonly IAudioService _service;

        public SnapshotHandle(IAudioService service, int id)
        {
            _service = service;
            Id = id;
        }

        public static SnapshotHandle Invalid => default;

        public int Id { get; }

        public bool IsValid => _service != null;

        public void Release(float fadeSeconds = 0f)
        {
            if (IsValid)
            {
                _service.ReleaseSnapshot(this, fadeSeconds);
            }
        }

        public bool Equals(SnapshotHandle other)
        {
            return ReferenceEquals(_service, other._service) && Id == other.Id;
        }

        public override bool Equals(object obj)
        {
            return obj is SnapshotHandle other && Equals(other);
        }

        public override int GetHashCode()
        {
            return Id;
        }

        public static bool operator ==(SnapshotHandle left, SnapshotHandle right)
        {
            return left.Equals(right);
        }

        public static bool operator !=(SnapshotHandle left, SnapshotHandle right)
        {
            return !left.Equals(right);
        }
    }
}
