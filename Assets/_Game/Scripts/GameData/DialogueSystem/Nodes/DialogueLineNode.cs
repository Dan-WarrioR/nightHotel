using System;
using NightHotel.GameData.Characters;
using UnityEngine;
using UnityEngine.Localization;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [Serializable]
    public sealed class DialogueLineNode : DialogueNode
    {
        [SerializeField] private DialogueCharacter speaker;
        [SerializeField] private Emotion emotion;
        [SerializeField] private LocalizedString text = new();
        [SerializeField] private string anchor;
        [SerializeField] private DialogueWindowPlacement placement;
        [SerializeField, DialogueOutput("Next")] private string next;

        public DialogueCharacter Speaker => speaker;
        public Emotion Emotion => emotion;
        public LocalizedString Text => text;
        public string Anchor => anchor;
        public DialogueWindowPlacement Placement => placement;
        public string Next => next;
    }
}
