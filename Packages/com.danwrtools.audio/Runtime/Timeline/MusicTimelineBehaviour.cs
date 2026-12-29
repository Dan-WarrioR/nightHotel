using UnityEngine;
using UnityEngine.Playables;

namespace DanWRTools.Audio.Timeline
{
    internal sealed class MusicTimelineBehaviour : PlayableBehaviour
    {
        private MusicTrack _track;
        private MusicPriority _priority;
        private float _fadeSeconds;
        private MusicHandle _handle;

        public void Configure(MusicTrack track, MusicPriority priority, float fadeSeconds)
        {
            _track = track;
            _priority = priority;
            _fadeSeconds = fadeSeconds;
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (_handle.IsValid || !_track || !Application.isPlaying)
            {
                return;
            }

            var timelineAudio = playerData as TimelineAudio;
            if (timelineAudio && timelineAudio.AudioService != null)
            {
                _handle = timelineAudio.AudioService.RequestMusic(_track, _priority, _fadeSeconds);
            }
        }

        public override void OnBehaviourPause(Playable playable, FrameData info)
        {
            if (playable.GetGraph().IsPlaying())
            {
                Release();
            }
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            Release();
        }

        private void Release()
        {
            _handle.Release(_fadeSeconds);
            _handle = MusicHandle.Invalid;
        }
    }
}
