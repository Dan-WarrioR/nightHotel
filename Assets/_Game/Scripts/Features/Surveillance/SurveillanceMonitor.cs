using System;
using System.Collections.Generic;
using NightHotel.Features.Rendering.Mirrors;
using Sirenix.OdinInspector;
using UnityEngine;
using UnityEngine.UIElements;

namespace NightHotel.Features.Surveillance
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class SurveillanceMonitor : MonoBehaviour
    {
        [Serializable]
        public struct FeedSlot
        {
            [SerializeField] private string elementName;
            [SerializeField, Required] private SecurityCamera camera;

            public string ElementName => elementName;
            public SecurityCamera Camera => camera;
        }

        private const string FeedImageClass = "feed__image";
        private const string FeedNameClass = "feed__name";
        private const string FeedTimeClass = "feed__time";
        private const string TaskbarClockName = "taskbar-clock";
        private const string FeedTimeFormat = @"hh\:mm\:ss";
        private const string ClockFormat = @"hh\:mm";
        private const int SecondsPerDay = 24 * 60 * 60;
        private const int FrustumPlaneCount = 6;
        private const int NoFeed = -1;

        [SerializeField, Required, FoldoutGroup("References")] private UIDocument document;
        [SerializeField, Required, FoldoutGroup("References")] private Renderer screenRenderer;
        [SerializeField, Required, FoldoutGroup("References")] private Material feedEffect;
        [SerializeField, Range(0, 23)] private int startHour = 23;
        [SerializeField, Range(0, 59)] private int startMinute = 47;
        [SerializeField] private List<FeedSlot> feeds = new();

        private readonly List<VisualElement> _feedImages = new();
        private readonly List<Label> _feedTimeLabels = new();
        private readonly List<float> _nextRenderTimes = new();
        private readonly ViewerCameraFinder _viewerCameraFinder = new();
        private readonly Plane[] _frustumPlanes = new Plane[FrustumPlaneCount];
        private Label _taskbarClock;
        private int _shownSecond = -1;

#if UNITY_EDITOR
        private void OnValidate()
        {
            document ??= GetComponent<UIDocument>();
        }
#endif

        private void Start()
        {
            var root = document.rootVisualElement;
            _taskbarClock = root.Q<Label>(TaskbarClockName);
            Debug.Assert(_taskbarClock != null, $"{name}: element {TaskbarClockName} is missing.", this);
            foreach (var feed in feeds)
            {
                BindFeed(root, feed);
            }
        }

        private void Update()
        {
            UpdateClock();
            if (!IsScreenSeen())
            {
                return;
            }

            float now = Time.unscaledTime;
            int feedIndex = FindMostOverdueFeed(now);
            if (feedIndex == NoFeed)
            {
                return;
            }

            var feedCamera = feeds[feedIndex].Camera;
            _nextRenderTimes[feedIndex] = now + feedCamera.FrameInterval;
            feedCamera.Render(feedEffect);
            _feedImages[feedIndex].MarkDirtyRepaint();
        }

        private void BindFeed(VisualElement root, FeedSlot feed)
        {
            var tile = root.Q(feed.ElementName);
            Debug.Assert(tile != null, $"{name}: feed element {feed.ElementName} is missing.", this);
            var image = tile.Q(className: FeedImageClass);
            var nameLabel = tile.Q<Label>(className: FeedNameClass);
            var timeLabel = tile.Q<Label>(className: FeedTimeClass);
            Debug.Assert(image != null && nameLabel != null && timeLabel != null, $"{name}: feed element {feed.ElementName} is incomplete.", this);

            image.style.backgroundImage = Background.FromRenderTexture(feed.Camera.Output);
            nameLabel.text = feed.Camera.DisplayName;
            _feedImages.Add(image);
            _feedTimeLabels.Add(timeLabel);
            _nextRenderTimes.Add(0f);
        }

        private bool IsScreenSeen()
        {
            var viewerCamera = _viewerCameraFinder.Find(null);
            if (!viewerCamera)
            {
                return false;
            }

            GeometryUtility.CalculateFrustumPlanes(viewerCamera, _frustumPlanes);
            return GeometryUtility.TestPlanesAABB(_frustumPlanes, screenRenderer.bounds);
        }

        private int FindMostOverdueFeed(float now)
        {
            int overdueIndex = NoFeed;
            for (int index = 0; index < _nextRenderTimes.Count; index++)
            {
                float dueTime = _nextRenderTimes[index];
                if (dueTime <= now && (overdueIndex == NoFeed || dueTime < _nextRenderTimes[overdueIndex]))
                {
                    overdueIndex = index;
                }
            }

            return overdueIndex;
        }

        private void UpdateClock()
        {
            int startSeconds = (startHour * 60 + startMinute) * 60;
            int second = (startSeconds + Mathf.FloorToInt(Time.timeSinceLevelLoad)) % SecondsPerDay;
            if (second == _shownSecond)
            {
                return;
            }

            _shownSecond = second;
            var time = TimeSpan.FromSeconds(second);
            string feedTime = time.ToString(FeedTimeFormat);
            foreach (var label in _feedTimeLabels)
            {
                label.text = feedTime;
            }

            if (_taskbarClock != null)
            {
                _taskbarClock.text = time.ToString(ClockFormat);
            }
        }
    }
}
