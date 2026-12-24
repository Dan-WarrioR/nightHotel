using System;
using System.Collections.Generic;
using NightHotel.GameData.DialogueSystem.Nodes;
using UnityEngine;

namespace NightHotel.GameData.DialogueSystem
{
    [CreateAssetMenu(fileName = "Dialogue", menuName = "Night Hotel/Dialogue")]
    public sealed class Dialogue : ScriptableObject
    {
        [Serializable]
        public sealed class NodeGroup
        {
            [SerializeField] private string title;
            [SerializeField] private List<string> nodeIds = new();

            public string Title => title;
            public IReadOnlyList<string> NodeIds => nodeIds;

            public NodeGroup(string title, IEnumerable<string> nodeIds)
            {
                this.title = title;
                this.nodeIds = new List<string>(nodeIds);
            }
        }

        [SerializeReference] private List<DialogueNode> nodes = new();
        [SerializeField] private List<NodeGroup> groups = new();

        public IReadOnlyList<DialogueNode> Nodes => nodes;
        public IReadOnlyList<NodeGroup> Groups => groups;

#if UNITY_EDITOR
        public void SetGroups(IEnumerable<NodeGroup> newGroups)
        {
            groups = new List<NodeGroup>(newGroups);
        }
#endif

        public DialogueStartNode FindStart()
        {
            foreach (var node in nodes)
            {
                if (node is DialogueStartNode startNode)
                {
                    return startNode;
                }
            }

            return null;
        }

        public DialogueNode FindNode(string nodeId)
        {
            if (string.IsNullOrWhiteSpace(nodeId))
            {
                return null;
            }

            foreach (var node in nodes)
            {
                if (node != null && node.Id == nodeId)
                {
                    return node;
                }
            }

            return null;
        }
    }
}
