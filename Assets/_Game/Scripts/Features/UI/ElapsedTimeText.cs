using System;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

namespace NightHotel.Features.UI
{
    public sealed class ElapsedTimeText : MonoBehaviour
    {
        private const string TimeFormat = @"mm\:ss";
        private const int NoSecondShown = -1;

        [SerializeField, Required, FoldoutGroup("References")] private TMP_Text text;

        public bool IsCounting { get; private set; }

        private float _startTime;
        private int _shownSecond = NoSecondShown;

#if UNITY_EDITOR
        private void OnValidate()
        {
            text ??= GetComponent<TMP_Text>();
        }
#endif

        public void Begin()
        {
            _startTime = Time.time;
            _shownSecond = NoSecondShown;
            IsCounting = true;
            Refresh();
        }

        public void Stop()
        {
            IsCounting = false;
        }

        private void Update()
        {
            if (IsCounting)
            {
                Refresh();
            }
        }

        private void Refresh()
        {
            int second = Mathf.Max(0, Mathf.FloorToInt(Time.time - _startTime));
            if (second == _shownSecond)
            {
                return;
            }

            _shownSecond = second;
            text.text = TimeSpan.FromSeconds(second).ToString(TimeFormat);
        }
    }
}
