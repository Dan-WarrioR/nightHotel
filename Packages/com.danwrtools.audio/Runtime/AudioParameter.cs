using UnityEngine;

namespace DanWRTools.Audio
{
    [CreateAssetMenu(menuName = "DanWR Tools/Audio/Parameter", fileName = "Parameter")]
    public sealed class AudioParameter : ScriptableObject
    {
        [SerializeField] private float minValue;
        [SerializeField] private float maxValue = 1f;
        [SerializeField] private float defaultValue;
        [SerializeField] private float seekSpeed;

        public float MinValue => minValue;

        public float MaxValue => maxValue;

        public float DefaultValue => defaultValue;

        public float SeekSpeed => seekSpeed;

        private void OnValidate()
        {
            maxValue = Mathf.Max(minValue, maxValue);
            defaultValue = Clamp(defaultValue);
            seekSpeed = Mathf.Max(0f, seekSpeed);
        }

        public float Clamp(float value)
        {
            return Mathf.Clamp(value, minValue, maxValue);
        }
    }
}
