using Sirenix.OdinInspector;
using UnityEngine;
using UniVRM10;

namespace NightHotel.Features.Characters.Expressions
{
    [RequireComponent(typeof(Vrm10Instance))]
    public sealed class CharacterBlink : MonoBehaviour
    {
        [SerializeField, Required, FoldoutGroup("References")] private Vrm10Instance vrmInstance;
        [SerializeField, BoxGroup("Timing"), MinMaxSlider(0.5f, 10f, true)] private Vector2 interval = new(2f, 6f);
        [SerializeField, BoxGroup("Timing"), Range(0.05f, 0.5f)] private float blinkDuration = 0.15f;
        [SerializeField, BoxGroup("Timing"), Range(0.05f, 1f)] private float closeDuration = 0.2f;

        private float _nextBlinkTime;
        private float _blinkStartTime = float.NegativeInfinity;
        private bool _isClosed;
        private float _closedWeight;

#if UNITY_EDITOR
        private void OnValidate()
        {
            vrmInstance ??= GetComponent<Vrm10Instance>();
        }
#endif

        public void Blink()
        {
            _blinkStartTime = Time.time;
            ScheduleNextBlink();
        }

        public void CloseEyes()
        {
            _isClosed = true;
        }

        public void OpenEyes()
        {
            _isClosed = false;
            ScheduleNextBlink();
        }

        private void OnEnable()
        {
            ScheduleNextBlink();
        }

        private void OnDisable()
        {
            _isClosed = false;
            _closedWeight = 0f;
            vrmInstance.Runtime.Expression.SetWeight(ExpressionKey.Blink, 0f);
        }

        private void Update()
        {
            if (!_isClosed && Time.time >= _nextBlinkTime)
            {
                Blink();
            }

            _closedWeight = Mathf.MoveTowards(_closedWeight, _isClosed ? 1f : 0f, Time.deltaTime / closeDuration);
            float progress = (Time.time - _blinkStartTime) / blinkDuration;
            float blinkWeight = progress is >= 0f and <= 1f ? 1f - Mathf.Abs(progress * 2f - 1f) : 0f;
            vrmInstance.Runtime.Expression.SetWeight(ExpressionKey.Blink, Mathf.Max(blinkWeight, _closedWeight));
        }

        private void ScheduleNextBlink()
        {
            _nextBlinkTime = Time.time + Random.Range(interval.x, interval.y);
        }
    }
}
