using System;
using UnityEngine;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [Serializable]
    public sealed class DialogueStartNode : DialogueNode
    {
        [SerializeField, DialogueOutput("Next")] private string next;

        public string Next => next;
    }
}
