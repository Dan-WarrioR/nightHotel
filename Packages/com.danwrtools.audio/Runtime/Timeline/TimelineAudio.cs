using UnityEngine;
using VContainer;

namespace DanWRTools.Audio.Timeline
{
    [AddComponentMenu("DanWR Tools/Audio/Timeline Audio")]
    public sealed class TimelineAudio : MonoBehaviour
    {
        public IAudioService AudioService { get; private set; }

        [Inject]
        public void Construct(IAudioService audioService)
        {
            AudioService = audioService;
        }
    }
}
