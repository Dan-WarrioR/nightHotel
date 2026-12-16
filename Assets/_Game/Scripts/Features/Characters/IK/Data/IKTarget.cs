using UnityEngine;

namespace NightHotel.Features.Characters.IK.Data
{
    public readonly struct IKTarget
    {
        public bool IsValid => _space != null;
        public Vector3 Position => _space.TransformPoint(_localPosition);
        public Quaternion Rotation => _space.rotation * _localRotation;

        private readonly Transform _space;
        private readonly Vector3 _localPosition;
        private readonly Quaternion _localRotation;

        private IKTarget(Transform space, Vector3 localPosition, Quaternion localRotation)
        {
            _space = space;
            _localPosition = localPosition;
            _localRotation = localRotation;
        }

        public static IKTarget At(Transform target)
        {
            Debug.Assert(target != null, "IK target transform is null.");
            return new IKTarget(target, Vector3.zero, Quaternion.identity);
        }

        public static IKTarget InSpace(Transform space, Vector3 localPosition, Quaternion localRotation)
        {
            Debug.Assert(space != null, "IK target space is null.");
            return new IKTarget(space, localPosition, localRotation);
        }

        public IKTarget RelativeTo(Transform space)
        {
            Debug.Assert(space != null && IsValid, "IK target space is null or the target is invalid.");
            return new IKTarget(space, space.InverseTransformPoint(Position), Quaternion.Inverse(space.rotation) * Rotation);
        }
    }
}
