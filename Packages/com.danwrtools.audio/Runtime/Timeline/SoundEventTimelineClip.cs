using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace DanWRTools.Audio.Timeline
{
    public sealed class SoundEventTimelineClip : PlayableAsset, ITimelineClipAsset
    {
        private const double FallbackDuration = 1d;

        [SerializeField] private SoundEvent soundEvent;
        [SerializeField] private ExposedReference<Transform> emitter;
        [SerializeField] private bool stopAtClipEnd;
        [SerializeField, Range(0f, 10f)] private float fadeOutSeconds;

        public ClipCaps clipCaps => ClipCaps.None;

        public override double duration
        {
            get
            {
                if (!soundEvent || soundEvent.Clips.Count == 0 || !soundEvent.Clips[0])
                {
                    return FallbackDuration;
                }

                return soundEvent.Clips[0].length;
            }
        }

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<SoundEventTimelineBehaviour>.Create(graph);
            playable.GetBehaviour().Configure(soundEvent, emitter.Resolve(graph.GetResolver()), stopAtClipEnd, fadeOutSeconds);
            return playable;
        }
    }
}
