using System;
using System.Collections.Generic;
using NightHotel.Features.Characters.IK.Data;
using NightHotel.Features.Characters.IK.Modifiers;
using NightHotel.GameData.IK;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters.IK.Poses
{
    [Serializable]
    public sealed class IKPoseEntry
    {
        [SerializeField] private AvatarIKGoal limb = AvatarIKGoal.RightHand;
        [SerializeField, Required] private Transform target;
        [SerializeField] private IKAnchor anchor = IKAnchor.Palm;
        [SerializeField] private Transform hint;
        [SerializeField] private HandPose handPose;
        [SerializeField] private Collider wrapSurface;
        [SerializeReference] private List<IKGoalModifier> modifiers = new();

        public AvatarIKGoal Limb => limb;
        public Transform Target => target;
        public IKAnchor Anchor => anchor;
        public HandPose HandPose => handPose;
        public Collider WrapSurface => wrapSurface;

        public IKGoal Evaluate(IKTarget ikTarget, in IKGoalContext context, Vector3 hintOffset, float weight, float grip)
        {
            Debug.Assert(ikTarget.IsValid, "IK pose entry target is invalid.");
            Vector3 position = ikTarget.Position;
            var goal = new IKGoal
            {
                Position = position,
                Rotation = ikTarget.Rotation,
                Hint = hint != null ? hint.position : context.Frame.GetDefaultHint(position, hintOffset),
                Weight = weight,
                RotationWeight = weight,
                Grip = grip,
            };

            foreach (var modifier in modifiers)
            {
                modifier?.Apply(context, ref goal);
            }

            return goal;
        }
    }
}
