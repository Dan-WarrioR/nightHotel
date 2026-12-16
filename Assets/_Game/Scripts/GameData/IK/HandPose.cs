using System;
using UnityEngine;

namespace NightHotel.GameData.IK
{
    [CreateAssetMenu(fileName = "HandPose", menuName = "Night Hotel/IK/Hand Pose")]
    public sealed class HandPose : ScriptableObject
    {
        [Serializable]
        private struct FingerCurl
        {
            [SerializeField, Range(MinCurlAngle, MaxCurlAngle)] private float proximal;
            [SerializeField, Range(MinCurlAngle, MaxCurlAngle)] private float intermediate;
            [SerializeField, Range(MinCurlAngle, MaxCurlAngle)] private float distal;

            public FingerCurl(float proximal, float intermediate, float distal)
            {
                this.proximal = proximal;
                this.intermediate = intermediate;
                this.distal = distal;
            }

            public float GetAngle(int jointIndex)
            {
                return jointIndex switch
                {
                    0 => proximal,
                    1 => intermediate,
                    _ => distal,
                };
            }
        }

        public const int FingerCount = 5;
        public const int JointsPerFinger = 3;
        private const float MinCurlAngle = -45f;
        private const float MaxCurlAngle = 120f;

        [SerializeField, Range(0f, 1f)] private float straighten;
        [SerializeField] private FingerCurl thumb = new(8f, 16f, 24f);
        [SerializeField] private FingerCurl index = new(44f, 56f, 36f);
        [SerializeField] private FingerCurl middle = new(44f, 56f, 36f);
        [SerializeField] private FingerCurl ring = new(44f, 56f, 36f);
        [SerializeField] private FingerCurl little = new(44f, 56f, 36f);

        public float Straighten => straighten;

        public float GetCurlAngle(int fingerIndex, int jointIndex)
        {
            Debug.Assert(fingerIndex is >= 0 and < FingerCount && jointIndex is >= 0 and < JointsPerFinger, $"Finger joint {fingerIndex}:{jointIndex} is out of range.", this);
            var finger = fingerIndex switch
            {
                0 => thumb,
                1 => index,
                2 => middle,
                3 => ring,
                _ => little,
            };
            return finger.GetAngle(jointIndex);
        }
    }
}
