using NightHotel.Features.Characters.IK.Poses;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NightHotel.Features.Characters.IK.Timeline
{
    public sealed class IKPoseClip : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField] private ExposedReference<IKPose> pose;
        [SerializeField, Range(0f, 1f)] private float grip = 1f;

        public ClipCaps clipCaps => ClipCaps.Blending;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<IKPoseBehaviour>.Create(graph);
            playable.GetBehaviour().Setup(pose.Resolve(graph.GetResolver()), grip);
            return playable;
        }
    }
}
