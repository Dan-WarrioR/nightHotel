using NightHotel.GameData.DialogueSystem;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace NightHotel.Features.DialogueSystem.Clips
{
    public sealed class DialogueLineClip : PlayableAsset, ITimelineClipAsset
    {
        [SerializeField] private DialogueCharacter speaker;
        [SerializeField] private LocalizedString text = new();
        [SerializeField] private string anchor;
        [SerializeField] private DialogueWindowPlacement placement;

        public ClipCaps clipCaps => ClipCaps.None;

        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            var playable = ScriptPlayable<DialogueLineBehaviour>.Create(graph);
            playable.GetBehaviour().Setup(speaker, text, anchor, placement);
            return playable;
        }
    }
}
