using System;
using System.Collections.Generic;
using NightHotel.GameData.DialogueSystem;
using NightHotel.GameData.DialogueSystem.Nodes;
using UnityEditor;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem.Editor
{
    public static class DialogueClipboard
    {
        [Serializable]
        private sealed class CopiedNode
        {
            [SerializeField] private string typeName;
            [SerializeField] private string json;
            [SerializeField] private List<DialogueLocalization.CopiedText> texts = new();

            public string TypeName => typeName;
            public string Json => json;
            public IReadOnlyList<DialogueLocalization.CopiedText> Texts => texts;

            public CopiedNode(string typeName, string json, List<DialogueLocalization.CopiedText> texts)
            {
                this.typeName = typeName;
                this.json = json;
                this.texts = texts;
            }
        }

        [Serializable]
        private sealed class CopiedNodes
        {
            [SerializeField] private List<CopiedNode> nodes = new();

            public List<CopiedNode> Nodes => nodes;
        }

        private const string Prefix = "NightHotelDialogueNodes:";
        private const string NodesPropertyName = "nodes";
        private const string IdPropertyName = "id";
        private const string PositionPropertyName = "position";
        private static readonly Vector2 PasteOffset = new(40f, 40f);

        public static bool CanPaste(string data)
        {
            return data != null && data.StartsWith(Prefix, StringComparison.Ordinal);
        }

        public static string Copy(SerializedObject serializedObject, IEnumerable<SerializedProperty> nodeProperties)
        {
            string ownedKeyPrefix = DialogueNodeView.CreateOwnedKeyPrefix(serializedObject);
            var copied = new CopiedNodes();
            foreach (var nodeProperty in nodeProperties)
            {
                if (nodeProperty.managedReferenceValue is not DialogueNode node || node is DialogueStartNode)
                {
                    continue;
                }

                var texts = DialogueLocalization.CopyOwnedTexts(nodeProperty, ownedKeyPrefix);
                copied.Nodes.Add(new CopiedNode(node.GetType().AssemblyQualifiedName, EditorJsonUtility.ToJson(node), texts));
            }

            return Prefix + JsonUtility.ToJson(copied);
        }

        public static List<string> Paste(SerializedObject serializedObject, string data)
        {
            var pastedIds = new List<string>();
            var copied = JsonUtility.FromJson<CopiedNodes>(data.Substring(Prefix.Length));
            if (copied == null)
            {
                return pastedIds;
            }

            var nodesProperty = serializedObject.FindProperty(NodesPropertyName);
            var idMap = new Dictionary<string, string>();
            var pastedNodes = new List<(int Index, CopiedNode Source)>();
            foreach (var copiedNode in copied.Nodes)
            {
                var nodeType = Type.GetType(copiedNode.TypeName);
                if (nodeType == null || nodeType == typeof(DialogueStartNode) || !typeof(DialogueNode).IsAssignableFrom(nodeType))
                {
                    continue;
                }

                var node = (DialogueNode)Activator.CreateInstance(nodeType);
                EditorJsonUtility.FromJsonOverwrite(copiedNode.Json, node);
                nodesProperty.arraySize++;
                int nodeIndex = nodesProperty.arraySize - 1;
                var nodeProperty = nodesProperty.GetArrayElementAtIndex(nodeIndex);
                nodeProperty.managedReferenceValue = node;
                var idProperty = nodeProperty.FindPropertyRelative(IdPropertyName);
                string pastedId = Guid.NewGuid().ToString("N");
                idMap[idProperty.stringValue] = pastedId;
                idProperty.stringValue = pastedId;
                nodeProperty.FindPropertyRelative(PositionPropertyName).vector2Value += PasteOffset;
                pastedNodes.Add((nodeIndex, copiedNode));
                pastedIds.Add(pastedId);
            }

            foreach (var (nodeIndex, source) in pastedNodes)
            {
                var nodeProperty = nodesProperty.GetArrayElementAtIndex(nodeIndex);
                RemapLinks(nodeProperty, idMap);
                string nodeId = nodeProperty.FindPropertyRelative(IdPropertyName).stringValue;
                DialogueLocalization.PasteTexts(nodeProperty, source.Texts, DialogueNodeView.CreateKeyHint(serializedObject, nodeId, string.Empty));
            }

            serializedObject.ApplyModifiedProperties();
            return pastedIds;
        }

        private static void RemapLinks(SerializedProperty nodeProperty, IReadOnlyDictionary<string, string> idMap)
        {
            var iterator = nodeProperty.Copy();
            var end = nodeProperty.GetEndProperty();
            while (iterator.Next(true) && !SerializedProperty.EqualContents(iterator, end))
            {
                if (iterator.propertyType == SerializedPropertyType.String && iterator.name != IdPropertyName && idMap.TryGetValue(iterator.stringValue, out string pastedId))
                {
                    iterator.stringValue = pastedId;
                }
            }
        }
    }
}
