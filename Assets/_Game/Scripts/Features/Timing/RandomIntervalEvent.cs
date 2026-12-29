using Sirenix.OdinInspector;
using UltEvents;
using UnityEngine;

namespace NightHotel.Features.Timing
{
    public sealed class RandomIntervalEvent : MonoBehaviour
    {
        [SerializeField, MinMaxSlider(0.1f, 60f, true)] private Vector2 interval = new(5f, 12f);
        [SerializeField] private UltEvent triggered = new();

        private float _secondsUntilNext;

        public void TriggerNow()
        {
            triggered.Invoke();
            ScheduleNext();
        }

        private void OnEnable()
        {
            ScheduleNext();
        }

        private void Update()
        {
            _secondsUntilNext -= Time.deltaTime;
            if (_secondsUntilNext <= 0f)
            {
                TriggerNow();
            }
        }

        private void ScheduleNext()
        {
            _secondsUntilNext = Random.Range(interval.x, interval.y);
        }
    }
}
