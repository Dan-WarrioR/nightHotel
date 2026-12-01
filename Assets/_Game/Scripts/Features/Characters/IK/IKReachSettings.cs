using System;
using PrimeTween;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    [Serializable]
    public struct IKReachSettings
    {
        [SerializeField] private float duration;
        [SerializeField] private Ease ease;
        [SerializeField] private float arcHeight;

        public IKReachSettings(float duration, Ease ease, float arcHeight)
        {
            this.duration = duration;
            this.ease = ease;
            this.arcHeight = arcHeight;
        }

        public float Duration => duration;
        public Ease Ease => ease;
        public float ArcHeight => arcHeight;
    }
}
