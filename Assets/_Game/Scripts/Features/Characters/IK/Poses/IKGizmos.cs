using UnityEngine;

namespace NightHotel.Features.Characters.IK.Poses
{
    public static class IKGizmos
    {
        private const float AxisLength = 0.12f;
        private static readonly Vector3 HandSize = new(0.08f, 0.02f, 0.1f);
        private static readonly Color PalmFillColor = new(1f, 0.85f, 0.2f, 0.35f);
        private static readonly Color PalmOutlineColor = new(1f, 0.85f, 0.2f, 1f);

        public static void DrawHandTarget(Transform target)
        {
            Vector3 position = target.position;
            Gizmos.color = Color.blue;
            Gizmos.DrawLine(position, position + target.forward * AxisLength);
            Gizmos.color = Color.green;
            Gizmos.DrawLine(position, position + target.up * AxisLength);

            Gizmos.matrix = Matrix4x4.TRS(position, target.rotation, Vector3.one);
            Gizmos.color = PalmFillColor;
            Gizmos.DrawCube(Vector3.zero, HandSize);
            Gizmos.color = PalmOutlineColor;
            Gizmos.DrawWireCube(Vector3.zero, HandSize);
            Gizmos.matrix = Matrix4x4.identity;
        }
    }
}
