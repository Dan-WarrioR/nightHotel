using System;
using NightHotel.Features.Characters.IK.Data;
using UnityEngine;

namespace NightHotel.Features.Characters.IK.Modifiers
{
    [Serializable]
    public sealed class RotationLead : IKGoalModifier
    {
        [SerializeField, Range(0.1f, 1f)] private float lead = 0.7f;

        public override void Apply(in IKGoalContext context, ref IKGoal goal)
        {
            goal.RotationWeight = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(goal.Weight / lead));
        }
    }
}
