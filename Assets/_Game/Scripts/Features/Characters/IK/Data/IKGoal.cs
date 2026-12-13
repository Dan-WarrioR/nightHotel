using UnityEngine;

namespace NightHotel.Features.Characters.IK.Data
{
    public struct IKGoal
    {
        public Vector3 Position { get; set; }
        public Quaternion Rotation { get; set; }
        public Vector3 Hint { get; set; }
        public float Weight { get; set; }
        public float RotationWeight { get; set; }
        public float Grip { get; set; }
    }
}
