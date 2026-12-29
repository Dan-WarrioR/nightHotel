using System.ComponentModel;
using UnityEngine.Timeline;

namespace DanWRTools.Audio.Timeline
{
    [DisplayName("DanWR Tools/Sound Event Track")]
    [TrackColor(0.95f, 0.6f, 0.2f)]
    [TrackClipType(typeof(SoundEventTimelineClip))]
    [TrackBindingType(typeof(TimelineAudio))]
    public sealed class SoundEventTimelineTrack : TrackAsset
    {
    }
}
