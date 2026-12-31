using UnityEngine;

namespace NightHotel.Core
{
    public readonly struct TransformRest
    {
        public Transform Parent { get; }
        public Vector3 LocalPosition { get; }
        public Quaternion LocalRotation { get; }
        public Vector3 LocalScale { get; }

        public TransformRest(Transform transform)
        {
            Debug.Assert(transform, "Cannot capture the rest pose of a missing transform.");
            Parent = transform.parent;
            transform.GetLocalPositionAndRotation(out var localPosition, out var localRotation);
            LocalPosition = localPosition;
            LocalRotation = localRotation;
            LocalScale = transform.localScale;
        }

        public void Restore(Transform transform)
        {
            transform.SetParent(Parent, false);
            transform.SetLocalPositionAndRotation(LocalPosition, LocalRotation);
            transform.localScale = LocalScale;
        }
    }
}
