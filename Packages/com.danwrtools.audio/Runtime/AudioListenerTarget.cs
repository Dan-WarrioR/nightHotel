using UnityEngine;
using VContainer;

namespace DanWRTools.Audio
{
    [AddComponentMenu("DanWR Tools/Audio/Audio Listener Target")]
    public sealed class AudioListenerTarget : MonoBehaviour
    {
        private IAudioService _audioService;

        [Inject]
        public void Construct(IAudioService audioService)
        {
            _audioService = audioService;
            if (isActiveAndEnabled)
            {
                _audioService.AddListenerTarget(transform);
            }
        }

        private void OnEnable()
        {
            _audioService?.AddListenerTarget(transform);
        }

        private void OnDisable()
        {
            _audioService?.RemoveListenerTarget(transform);
        }
    }
}
