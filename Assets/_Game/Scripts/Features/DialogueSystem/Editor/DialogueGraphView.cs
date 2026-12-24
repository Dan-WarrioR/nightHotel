using System;
using System.Collections.Generic;
using System.Linq;
using NightHotel.GameData.DialogueSystem;
using NightHotel.GameData.DialogueSystem.Nodes;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace NightHotel.Features.DialogueSystem.Editor
{
    public sealed class DialogueGraphView : GraphView
    {
        private const string NodesPropertyName = "nodes";
        private const string PositionPropertyName = "position";
        private const string DefaultGroupTitle = "Group";
        private const string GroupsUndoName = "Edit Dialogue Groups";
        private static readonly Vector2 StartNodePosition = new(0f, 200f);

        private readonly SerializedObject _serializedObject;
        private readonly Dialogue _dialogue;
        private readonly Dictionary<string, DialogueNodeView> _nodeViews = new();
        private readonly Func<string, int> _countWindows;
        private bool _isRebuilding;
        private bool _isValidationScheduled;

        public DialogueGraphView(SerializedObject serializedObject, Func<string, int> countWindows)
        {
            _serializedObject = serializedObject;
            _dialogue = (Dialogue)serializedObject.targetObject;
            _countWindows = countWindows;
            SetupZoom(ContentZoomer.DefaultMinScale, ContentZoomer.DefaultMaxScale);
            this.AddManipulator(new ContentDragger());
            this.AddManipulator(new SelectionDragger());
            this.AddManipulator(new RectangleSelector());
            var grid = new GridBackground();
            Insert(0, grid);
            grid.StretchToParentSize();
            graphViewChanged = OnGraphViewChanged;
            serializeGraphElements = elements => DialogueClipboard.Copy(_serializedObject, elements.OfType<DialogueNodeView>().Select(nodeView => nodeView.NodeProperty));
            canPasteSerializedData = DialogueClipboard.CanPaste;
            unserializeAndPaste = (_, data) => PasteNodes(data);
            elementsAddedToGroup = (_, _) => SaveGroups(Array.Empty<Group>());
            elementsRemovedFromGroup = (_, _) => SaveGroups(Array.Empty<Group>());
            groupTitleChanged = (_, _) => SaveGroups(Array.Empty<Group>());
            if (_dialogue.FindStart() == null)
            {
                AppendNode(new DialogueStartNode(), StartNodePosition);
            }

            Rebuild();
        }

        public void Rebuild()
        {
            _isRebuilding = true;
            _serializedObject.Update();
            foreach (var element in graphElements.ToList())
            {
                RemoveElement(element);
            }

            _nodeViews.Clear();
            var nodesProperty = _serializedObject.FindProperty(NodesPropertyName);
            for (int nodeIndex = 0; nodeIndex < nodesProperty.arraySize; nodeIndex++)
            {
                var nodeProperty = nodesProperty.GetArrayElementAtIndex(nodeIndex);
                if (nodeProperty.managedReferenceValue != null)
                {
                    var nodeView = new DialogueNodeView(_serializedObject, nodeProperty, ScheduleRebuild, ScheduleValidation, _countWindows);
                    _nodeViews.Add(nodeView.NodeId, nodeView);
                    AddElement(nodeView);
                }
            }

            foreach (var nodeView in _nodeViews.Values)
            {
                foreach (var outputPort in nodeView.OutputPorts)
                {
                    if (_nodeViews.TryGetValue(nodeView.GetConnectedNodeId(outputPort), out var targetView) && targetView.InputPort != null)
                    {
                        AddElement(outputPort.ConnectTo(targetView.InputPort));
                    }
                }
            }

            foreach (var nodeGroup in _dialogue.Groups)
            {
                var group = new Group { title = nodeGroup.Title };
                AddElement(group);
                group.AddElements(nodeGroup.NodeIds.Where(_nodeViews.ContainsKey).Select(nodeId => _nodeViews[nodeId]));
            }

            this.Bind(_serializedObject);
            _isRebuilding = false;
            new DialogueValidator().ShowWarnings(_nodeViews);
        }

        public override List<Port> GetCompatiblePorts(Port startPort, NodeAdapter nodeAdapter)
        {
            return ports.Where(port => port.direction != startPort.direction && port.node != startPort.node).ToList();
        }

        public override void BuildContextualMenu(ContextualMenuPopulateEvent evt)
        {
            base.BuildContextualMenu(evt);
            if (evt.target is not GraphView)
            {
                return;
            }

            Vector2 nodePosition = contentViewContainer.WorldToLocal(evt.mousePosition);
            foreach (var nodeType in TypeCache.GetTypesDerivedFrom<DialogueNode>().Where(type => !type.IsAbstract && type != typeof(DialogueStartNode)))
            {
                evt.menu.AppendAction($"Create/{DialogueNodeView.CreateTitle(nodeType)}", _ => CreateNode(nodeType, nodePosition));
            }

            var groupStatus = selection.OfType<DialogueNodeView>().Any() ? DropdownMenuAction.Status.Normal : DropdownMenuAction.Status.Disabled;
            evt.menu.AppendAction("Group Selected Nodes", _ => GroupSelection(), groupStatus);
        }

        private void CreateNode(Type nodeType, Vector2 nodePosition)
        {
            _serializedObject.Update();
            AppendNode((DialogueNode)Activator.CreateInstance(nodeType), nodePosition);
            Rebuild();
        }

        private void AppendNode(DialogueNode node, Vector2 nodePosition)
        {
            var nodesProperty = _serializedObject.FindProperty(NodesPropertyName);
            nodesProperty.arraySize++;
            var nodeProperty = nodesProperty.GetArrayElementAtIndex(nodesProperty.arraySize - 1);
            nodeProperty.managedReferenceValue = node;
            nodeProperty.FindPropertyRelative(PositionPropertyName).vector2Value = nodePosition;
            _serializedObject.ApplyModifiedProperties();
        }

        private void PasteNodes(string data)
        {
            _serializedObject.Update();
            var pastedIds = DialogueClipboard.Paste(_serializedObject, data);
            Rebuild();
            ClearSelection();
            foreach (string pastedId in pastedIds.Where(_nodeViews.ContainsKey))
            {
                AddToSelection(_nodeViews[pastedId]);
            }
        }

        private GraphViewChange OnGraphViewChanged(GraphViewChange change)
        {
            _serializedObject.Update();
            var removedElements = change.elementsToRemove ?? new List<GraphElement>();
            foreach (var edge in removedElements.OfType<Edge>())
            {
                if (edge.output?.node is DialogueNodeView outputView)
                {
                    outputView.SetConnectedNodeId(edge.output, string.Empty);
                }
            }

            foreach (var edge in change.edgesToCreate ?? new List<Edge>())
            {
                if (edge.output.node is DialogueNodeView outputView && edge.input.node is DialogueNodeView inputView)
                {
                    outputView.SetConnectedNodeId(edge.output, inputView.NodeId);
                }
            }

            var movedElements = change.movedElements ?? new List<GraphElement>();
            var movedViews = movedElements.OfType<DialogueNodeView>().Concat(movedElements.OfType<Group>().SelectMany(group => group.containedElements.OfType<DialogueNodeView>()));
            foreach (var movedView in movedViews.Distinct())
            {
                movedView.SavePosition();
            }

            var removedViews = removedElements.OfType<DialogueNodeView>().ToList();
            RemoveNodes(removedViews);
            _serializedObject.ApplyModifiedProperties();
            var removedGroups = removedElements.OfType<Group>().ToList();
            if (removedGroups.Count > 0)
            {
                SaveGroups(removedGroups);
            }

            if (removedViews.Count > 0)
            {
                ScheduleRebuild();
            }
            else
            {
                ScheduleValidation();
            }

            return change;
        }

        private void RemoveNodes(IReadOnlyCollection<DialogueNodeView> removedViews)
        {
            if (removedViews.Count == 0)
            {
                return;
            }

            var removedIds = new HashSet<string>(removedViews.Select(view => view.NodeId));
            foreach (var removedView in removedViews)
            {
                DialogueLocalization.RemoveOwnedEntries(removedView.NodeProperty, removedView.NodeProperty.managedReferenceValue.GetType(), DialogueNodeView.CreateOwnedKeyPrefix(_serializedObject));
            }

            foreach (var nodeView in _nodeViews.Values.Where(nodeView => !removedIds.Contains(nodeView.NodeId)))
            {
                nodeView.ClearConnectionsTo(removedIds);
            }

            var nodesProperty = _serializedObject.FindProperty(NodesPropertyName);
            for (int nodeIndex = nodesProperty.arraySize - 1; nodeIndex >= 0; nodeIndex--)
            {
                var node = nodesProperty.GetArrayElementAtIndex(nodeIndex).managedReferenceValue as DialogueNode;
                if (node == null || removedIds.Contains(node.Id))
                {
                    nodesProperty.DeleteArrayElementAtIndex(nodeIndex);
                }
            }
        }

        private void GroupSelection()
        {
            var group = new Group { title = DefaultGroupTitle };
            AddElement(group);
            group.AddElements(selection.OfType<DialogueNodeView>().ToList());
            SaveGroups(Array.Empty<Group>());
        }

        private void SaveGroups(ICollection<Group> removedGroups)
        {
            if (_isRebuilding)
            {
                return;
            }

            _serializedObject.ApplyModifiedProperties();
            Undo.RecordObject(_dialogue, GroupsUndoName);
            var groups = graphElements.OfType<Group>().Where(group => !removedGroups.Contains(group));
            _dialogue.SetGroups(groups.Select(group => new Dialogue.NodeGroup(group.title, group.containedElements.OfType<DialogueNodeView>().Select(nodeView => nodeView.NodeId))));
            EditorUtility.SetDirty(_dialogue);
            _serializedObject.Update();
        }

        private void ScheduleRebuild()
        {
            schedule.Execute(Rebuild);
        }

        private void ScheduleValidation()
        {
            if (_isValidationScheduled)
            {
                return;
            }

            _isValidationScheduled = true;
            schedule.Execute(() =>
            {
                _isValidationScheduled = false;
                new DialogueValidator().ShowWarnings(_nodeViews);
            });
        }
    }
}
