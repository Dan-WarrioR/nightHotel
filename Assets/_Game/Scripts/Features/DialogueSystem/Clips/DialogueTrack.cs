using UnityEngine.Timeline;

namespace NightHotel.Features.DialogueSystem.Clips
{
    [TrackColor(0.95f, 0.72f, 0.3f)]
    [TrackClipType(typeof(DialogueLineClip))]
    [TrackClipType(typeof(DialoguePlayClip))]
    [TrackBindingType(typeof(DialogueRunner))]
    public sealed class DialogueTrack : TrackAsset
    {
    }
}
