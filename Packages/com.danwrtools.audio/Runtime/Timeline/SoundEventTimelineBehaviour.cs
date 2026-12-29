using UnityEngine;
using UnityEngine.Playables;

namespace DanWRTools.Audio.Timeline
{
    internal sealed class SoundEventTimelineBehaviour : PlayableBehaviour
    {
        private SoundEvent _soundEvent;
        private Transform _emitter;
        private bool _stopAtClipEnd;
        private float _fadeOutSeconds;
        private SoundHandle _handle;
        private bool _hasStarted;

        public void Configure(SoundEvent soundEvent, Transform emitter, bool stopAtClipEnd, float fadeOutSeconds)
        {
            _soundEvent = soundEvent;
            _emitter = emitter;
            _stopAtClipEnd = stopAtClipEnd;
            _fadeOutSeconds = fadeOutSeconds;
        }

        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
            if (_hasStarted || !_soundEvent || !Application.isPlaying)
            {
                return;
            }

            var timelineAudio = playerData as TimelineAudio;
            if (!timelineAudio || timelineAudio.AudioService == null)
            {
                return;
            }

            _hasStarted = true;
            var audioService = timelineAudio.AudioService;
            if (!_soundEvent.Is3D)
            {
                _handle = audioService.Play(_soundEvent);
            }
            else
            {
                _handle = audioService.Play(_soundEvent, _emitter ? _emitter : timelineAudio.transform);
            }
        }

        public override void OnBehaviourPause(Playable playable, FrameData info)
        {
            if (!_hasStarted || !playable.GetGraph().IsPlaying())
            {
                return;
            }

            _hasStarted = false;
            StopIfRequested();
        }

        public override void OnPlayableDestroy(Playable playable)
        {
            StopIfRequested();
            _hasStarted = false;
        }

        private void StopIfRequested()
        {
            if (_stopAtClipEnd)
            {
                _handle.Stop(_fadeOutSeconds);
            }

            _handle = SoundHandle.Invalid;
        }
    }
}
