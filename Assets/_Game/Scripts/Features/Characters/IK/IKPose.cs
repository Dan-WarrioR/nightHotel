using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using PrimeTween;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Characters.IK
{
    public sealed class IKPose : MonoBehaviour
    {
        [Serializable]
        private struct Entry
        {
            [SerializeField] private AvatarIKGoal limb;
            [SerializeField, Required] private Transform target;
            [SerializeField, Range(0f, 1f)] private float grip;

            public AvatarIKGoal Limb => limb;
            public Transform Target => target;
            public float Grip => grip;
        }

        [SerializeField] private List<Entry> entries = new();
        [SerializeField, BoxGroup("Blend")] private float blendInDuration = 0.25f;
        [SerializeField, BoxGroup("Blend")] private float blendOutDuration = 0.25f;
        [SerializeField, BoxGroup("Blend")] private Ease ease = Ease.InOutQuad;

        public bool TryAcquire(CharacterIK characterIK)
        {
            foreach (Entry entry in entries)
            {
                IKLimb limb = characterIK.GetLimb(entry.Limb);
                if (limb == null || !limb.TryAcquire(this))
                {
                    Release(characterIK);
                    return false;
                }
            }

            return true;
        }

        public void Release(CharacterIK characterIK)
        {
            foreach (Entry entry in entries)
            {
                characterIK.GetLimb(entry.Limb)?.Release(this);
            }
        }

        public UniTask BlendInAsync(CharacterIK characterIK, CancellationToken cancellationToken)
        {
            var blends = new List<UniTask>(entries.Count);
            foreach (Entry entry in entries)
            {
                IKLimb limb = characterIK.GetLimb(entry.Limb);
                limb.Target = IKTarget.At(entry.Target);
                blends.Add(limb.BlendAsync(1f, entry.Grip, blendInDuration, ease, cancellationToken));
            }

            return UniTask.WhenAll(blends);
        }

        public UniTask BlendOutAsync(CharacterIK characterIK, CancellationToken cancellationToken)
        {
            var blends = new List<UniTask>(entries.Count);
            foreach (Entry entry in entries)
            {
                blends.Add(characterIK.GetLimb(entry.Limb).BlendAsync(0f, 0f, blendOutDuration, ease, cancellationToken));
            }

            return UniTask.WhenAll(blends);
        }

#if UNITY_EDITOR
        private void OnDrawGizmos()
        {
            foreach (Entry entry in entries)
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
