using System;
using NightHotel.GameData.Tags;
using UnityEngine;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [Serializable]
    public sealed class DialogueEventNode : DialogueNode
    {
        [SerializeField] private GameTagSo gameTag;
        [SerializeField, DialogueOutput("Next")] private string next;

        public GameTagSo GameTag => gameTag;
        public string Next => next;
    }
}
