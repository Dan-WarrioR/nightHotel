using UnityEngine;
using VContainer;

namespace DanWRTools.Audio
{
    [AddComponentMenu("DanWR Tools/Audio/Music Request")]
    public sealed class MusicRequest : MonoBehaviour
    {
        [SerializeField] private MusicTrack track;
        [SerializeField] private MusicPriority priority = MusicPriority.Level;
        [SerializeField] private bool requestOnEnable = true;
        [SerializeField, Range(0f, 10f)] private float fadeSeconds = 2f;

        public bool IsRequested => _handle.IsValid || _isRequestPending;

        private IAudioService _audioService;
        private MusicHandle _handle;
        private bool _isRequestPending;

        [Inject]
        public void Construct(IAudioService audioService)
        {
            _audioService = audioService;
            if (_isRequestPending && isActiveAndEnabled)
            {
                _isRequestPending = false;
                Request();
            }

            _isRequestPending = false;
        }

        public void Request()
        {
            if (!track)
            {
                Debug.LogError($"{name}: music request has no track.", this);
                return;
            }

            if (_audioService == null)
            {
                _isRequestPending = true;
                return;
            }

            if (!_handle.IsValid)
            {
                _handle = _audioService.RequestMusic(track, priority, fadeSeconds);
            }
        }

        public void Release()
        {
            _isRequestPending = false;
            _handle.Release(fadeSeconds);
            _handle = MusicHandle.Invalid;
        }

        private void OnEnable()
        {
            if (requestOnEnable)
            {
                Request();
            }
        }

        private void OnDisable()
        {
            Release();
        }
    }
}
