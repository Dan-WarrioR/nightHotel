using UnityEngine;

namespace DanWRTools.Audio
{
    [CreateAssetMenu(menuName = "DanWR Tools/Audio/Parameter", fileName = "Parameter")]
    public sealed class AudioParameter : ScriptableObject
    {
        [SerializeField] private float minValue;
        [SerializeField] private float maxValue = 1f;
        [SerializeField] private float defaultValue;

        public float MinValue => minValue;

        public float MaxValue => maxValue;

        public float DefaultValue => defaultValue;

        private void OnValidate()
        {
            maxValue = Mathf.Max(minValue, maxValue);
            defaultValue = Clamp(defaultValue);
        }

        public float Clamp(float value)
        {
            return Mathf.Clamp(value, minValue, maxValue);
        }
    }
}
