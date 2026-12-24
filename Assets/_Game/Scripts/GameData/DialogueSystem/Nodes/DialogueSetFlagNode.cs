using System;
using UnityEngine;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [Serializable]
    public sealed class DialogueSetFlagNode : DialogueNode
    {
        [SerializeField] private string flag;
        [SerializeField] private bool value = true;
        [SerializeField, DialogueOutput("Next")] private string next;

        public string Flag => flag;
        public bool Value => value;
        public string Next => next;
    }
}
