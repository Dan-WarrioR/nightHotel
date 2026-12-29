using System;
using UnityEngine;

namespace DanWRTools.Audio
{
    [Serializable]
    public sealed class SoundParameterCurve
    {
        [SerializeField] private AudioParameter parameter;
        [SerializeField] private AnimationCurve volume = AnimationCurve.Constant(0f, 1f, 1f);
        [SerializeField] private AnimationCurve pitch = AnimationCurve.Constant(0f, 1f, 1f);

        public AudioParameter Parameter => parameter;

        public float EvaluateVolume(float value)
        {
            return Mathf.Max(0f, volume.Evaluate(value));
        }

        public float EvaluatePitch(float value)
        {
            return Mathf.Max(0f, pitch.Evaluate(value));
        }
    }
}
