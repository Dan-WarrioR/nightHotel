using System.Collections.Generic;
using NightHotel.Features.Characters.IK.Data;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters.IK.Poses
{
    public sealed class IKPose : MonoBehaviour
    {
        [SerializeField] private Transform standPoint;
        [SerializeField, BoxGroup("Blend")] private IKBlendSettings blendIn = new(0.25f, Ease.InOutQuad);
        [SerializeField, BoxGroup("Blend")] private IKBlendSettings blendOut = new(0.25f, Ease.InOutQuad);
        [SerializeField, Range(0f, 45f)] private float maxLeanAngle;
        [SerializeField] private List<IKPoseEntry> entries = new();

        public Transform StandPoint => standPoint;
        public float MaxLeanAngle => maxLeanAngle;
        public IKBlendSettings BlendIn => blendIn;
        public IKBlendSettings BlendOut => blendOut;
        public IReadOnlyList<IKPoseEntry> Entries => entries;

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            var selected = UnityEditor.Selection.activeTransform;
            if (selected == null || !selected.IsChildOf(transform))
            {
                return;
            }

            foreach (var entry in entries)
            {
                if (entry.Target != null)
                {
                    IKGizmos.DrawHandTarget(entry.Target);
                }
            }
        }
#endif
    }
}
