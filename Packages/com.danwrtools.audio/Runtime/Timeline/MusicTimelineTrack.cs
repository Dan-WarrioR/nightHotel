using System.ComponentModel;
using UnityEngine.Timeline;

namespace DanWRTools.Audio.Timeline
{
    [DisplayName("DanWR Tools/Music Track")]
    [TrackColor(0.45f, 0.35f, 0.9f)]
    [TrackClipType(typeof(MusicTimelineClip))]
    [TrackBindingType(typeof(TimelineAudio))]
    public sealed class MusicTimelineTrack : TrackAsset
    {
    }
}
