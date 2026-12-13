using System;
using PrimeTween;
using UnityEngine;

namespace NightHotel.Features.Characters.IK.Data
{
    [Serializable]
    public struct IKBlendSettings
    {
        [SerializeField] private float duration;
        [SerializeField] private Ease ease;

        public IKBlendSettings(float duration, Ease ease)
        {
            this.duration = duration;
            this.ease = ease;
        }

        public float Duration => duration;
        public Ease Ease => ease;
    }
}
