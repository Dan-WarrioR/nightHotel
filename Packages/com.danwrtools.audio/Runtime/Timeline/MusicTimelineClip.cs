using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace DanWRTools.Audio.Timeline
{
    public sealed class MusicTimelineClip : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField] private MusicTrack track;
        [SerializeField] private MusicPriority priority = MusicPriority.Cutscene;
        [SerializeField, Range(0f, 10f)] private float fadeSeconds = 2f;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<MusicTimelineBehaviour>.Create(graph);
            playable.GetBehaviour().Configure(track, priority, fadeSeconds);
            return playable;
        }
    }
}
