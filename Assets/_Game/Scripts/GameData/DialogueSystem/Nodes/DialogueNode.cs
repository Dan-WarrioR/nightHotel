using System;
using UnityEngine;

namespace NightHotel.GameData.DialogueSystem.Nodes
{
    [Serializable]
    public abstract class DialogueNode
    {
        [SerializeField] private string id = Guid.NewGuid().ToString("N");
        [SerializeField] private Vector2 position;

        public string Id => id;
    }
}
