using System.Collections.Generic;
using PrimeTween;
using UnityEngine;

namespace NightHotel.Features.Rendering.Darkness
{
    public sealed class DarknessSource : MonoBehaviour
    {
        private const float NoRadius = 0f;
        private static readonly List<DarknessSource> ActiveSources = new();

        [SerializeField] private float maxRadius = 4f;
        [SerializeField] private float spreadDuration = 6f;
        [SerializeField] private float recedeDuration = 2f;
        [SerializeField] private Ease ease = Ease.InOutSine;

        public static IReadOnlyList<DarknessSource> Active => ActiveSources;

        public float Radius { get; private set; }
        public bool IsSpreading => _targetRadius > NoRadius;

        private float _targetRadius;
        private Tween _spread;

        public void Spread()
        {
            AnimateTo(maxRadius, spreadDuration);
        }

        public void Recede()
        {
            AnimateTo(NoRadius, recedeDuration);
        }

        public void Toggle()
        {
            if (IsSpreading)
            {
                Recede();
                return;
            }

            Spread();
        }

        private void OnDisable()
        {
            _spread.Stop();
            Radius = NoRadius;
            _targetRadius = NoRadius;
            ActiveSources.Remove(this);
        }

        private void AnimateTo(float radius, float duration)
        {
            _spread.Stop();
            _targetRadius = radius;
            if (!ActiveSources.Contains(this))
            {
                ActiveSources.Add(this);
            }

            float fullRange = Mathf.Max(maxRadius, Mathf.Epsilon);
            float scaledDuration = duration * Mathf.Abs(radius - Radius) / fullRange;
            _spread = Tween.Custom(this, Radius, radius, scaledDuration, (source, value) => source.Radius = value, ease)
                .OnComplete(this, source => source.RemoveIfEmpty());
        }

        private void RemoveIfEmpty()
        {
            if (Radius <= NoRadius)
            {
                ActiveSources.Remove(this);
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetActiveSources()
        {
            ActiveSources.Clear();
        }
    }
}
