using System;
using NightHotel.Features.Characters.IK.Data;

namespace NightHotel.Features.Characters.IK.Modifiers
{
    [Serializable]
    public abstract class IKGoalModifier
    {
        public abstract void Apply(in IKGoalContext context, ref IKGoal goal);
    }
}
