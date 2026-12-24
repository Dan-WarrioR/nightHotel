using System;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class DialogueOutputAttribute : Attribute
    {
        public string Label { get; }
        public int MaxCount { get; set; } = int.MaxValue;

        public DialogueOutputAttribute()
        {
            Label = string.Empty;
        }

        public DialogueOutputAttribute(string label)
        {
            Label = label;
        }
    }
}
