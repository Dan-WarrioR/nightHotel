using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Localization;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [Serializable]
    public sealed class DialogueChoiceNode : DialogueNode
    {
        [Serializable]
        public sealed class Option
        {
            [SerializeField] private LocalizedString text = new();
            [SerializeField, DialogueOutput] private string next;

            public LocalizedString Text => text;
            public string Next => next;
        }

        public const int MaxOptionalOptions = 4;

        [SerializeField] private string anchor;
        [SerializeField] private DialogueWindowPlacement placement = DialogueWindowPlacement.FollowViewPosition;
        [SerializeField] private LocalizedString primaryText = new();
        [SerializeField, DialogueOutput("Primary")] private string primaryNext;
        [SerializeField, DialogueOutput("Optional", MaxCount = MaxOptionalOptions)] private List<Option> options = new();

        public string Anchor => anchor;
        public DialogueWindowPlacement Placement => placement;
        public LocalizedString PrimaryText => primaryText;
        public string PrimaryNext => primaryNext;
        public IReadOnlyList<Option> Options => options;
    }
}
