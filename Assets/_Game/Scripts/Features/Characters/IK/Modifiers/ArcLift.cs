using System;
using NightHotel.Features.Characters.IK.Data;
using UnityEngine;

namespace NightHotel.Features.Characters.IK.Modifiers
{
    [Serializable]
    public sealed class ArcLift : IKGoalModifier
    {
        [SerializeField] private float height = 0.12f;

        public override void Apply(in IKGoalContext context, ref IKGoal goal)
        {
            goal.Position += context.Frame.CharacterRoot.up * (height * Mathf.Sin(Mathf.PI * goal.Weight));
        }
    }
}
