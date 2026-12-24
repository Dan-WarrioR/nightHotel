using System;
using UnityEngine;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [Serializable]
    public sealed class DialogueBranchNode : DialogueNode
    {
        [SerializeField] private string flag;
        [SerializeField, DialogueOutput("True")] private string trueNext;
        [SerializeField, DialogueOutput("False")] private string falseNext;

        public string Flag => flag;
        public string TrueNext => trueNext;
        public string FalseNext => falseNext;
    }
}
