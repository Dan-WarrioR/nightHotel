using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NightHotel.Features.Characters.IK.Timeline
{
    [TrackColor(0.35f, 0.8f, 0.55f)]
    [TrackClipType(typeof(IKPoseClip))]
    [TrackBindingType(typeof(CharacterIK))]
    public sealed class IKPoseTrack : TrackAsset
    {
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<IKPoseMixerBehaviour>.Create(graph, inputCount);
        }
    }
}
