using NightHotel.GameData.DialogueSystem;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NightHotel.Features.DialogueSystem.Clips
{
    public sealed class DialoguePlayClip : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField] private Dialogue dialogue;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<DialoguePlayBehaviour>.Create(graph);
            playable.GetBehaviour().Setup(dialogue);
            return playable;
        }
    }
}
