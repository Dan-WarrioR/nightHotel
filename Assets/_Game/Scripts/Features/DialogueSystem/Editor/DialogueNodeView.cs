using System;
using System.Collections.Generic;
using System.Reflection;
using NightHotel.GameData.DialogueSystem.Nodes;
using UnityEditor;
using UnityEditor.Experimental.GraphView;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.UIElements;

namespace NightHotel.Features.DialogueSystem.Editor
{
    public sealed class DialogueNodeView : Node
    {
        private const float NodeWidth = 300f;
        private const float FieldLabelWidth = 60f;
        private const int NodeIdKeyLength = 8;
        private const string IdPropertyName = "id";
        private const string PositionPropertyName = "position";
        private const string LocalizationFoldoutTitle = "Localization";
        private static readonly Color ListPortColor = new(0.45f, 0.75f, 1f);
        private static readonly Color HintColor = new(0.7f, 0.7f, 0.7f);
        private static readonly Color WarningBackgroundColor = new(0.55f, 0.35f, 0.05f, 0.9f);

        public string NodeId { get; }
        public bool IsStart { get; }
        public SerializedProperty NodeProperty { get; }
        public Port InputPort { get; }
        public IReadOnlyList<Port> OutputPorts => _outputPorts;

        private readonly SerializedObject _serializedObject;
        private readonly Action _onStructureChanged;
        private readonly Action _onContentChanged;
        private readonly Func<string, int> _countWindows;
        private readonly List<Port> _outputPorts = new();
        private readonly Label _warningLabel = new();

        public DialogueNodeView(SerializedObject serializedObject, SerializedProperty nodeProperty, Action onStructureChanged, Action onContentChanged, Func<string, int> countWindows)
        {
            _serializedObject = serializedObject;
            _onStructureChanged = onStructureChanged;
            _onContentChanged = onContentChanged;
            _countWindows = countWindows;
            NodeProperty = nodeProperty;
            NodeId = nodeProperty.FindPropertyRelative(IdPropertyName).stringValue;
            var node = nodeProperty.managedReferenceValue;
            IsStart = node is DialogueStartNode;
            title = CreateTitle(node.GetType());
            mainContainer.style.width = NodeWidth;
            _warningLabel.style.whiteSpace = WhiteSpace.Normal;
            _warningLabel.style.backgroundColor = WarningBackgroundColor;
            _warningLabel.style.display = DisplayStyle.None;
            mainContainer.Insert(1, _warningLabel);
            SetPosition(new Rect(nodeProperty.FindPropertyRelative(PositionPropertyName).vector2Value, Vector2.zero));

            if (IsStart)
            {
                capabilities &= ~(Capabilities.Deletable | Capabilities.Copiable);
            }
            else
            {
                InputPort = InstantiatePort(Orientation.Horizontal, Direction.Input, Port.Capacity.Multi, typeof(bool));
                InputPort.portName = string.Empty;
                inputContainer.Add(InputPort);
            }

            BuildFields(node);
            RefreshExpandedState();
            RefreshPorts();
        }

        public static string CreateOwnedKeyPrefix(SerializedObject serializedObject)
        {
            return serializedObject.targetObject.name + "/";
        }

        public static string CreateKeyHint(SerializedObject serializedObject, string nodeId, string suffix)
        {
            string shortId = nodeId.Length > NodeIdKeyLength ? nodeId.Substring(0, NodeIdKeyLength) : nodeId;
            string key = CreateOwnedKeyPrefix(serializedObject) + shortId;
            return string.IsNullOrWhiteSpace(suffix) ? key : $"{key}/{suffix}";
        }

        public string GetConnectedNodeId(Port outputPort)
        {
            return FindPortProperty(outputPort).stringValue;
        }

        public void SetConnectedNodeId(Port outputPort, string nodeId)
        {
            FindPortProperty(outputPort).stringValue = nodeId;
        }

        public void ClearConnectionsTo(ICollection<string> removedNodeIds)
        {
            foreach (var outputPort in _outputPorts)
            {
                if (removedNodeIds.Contains(GetConnectedNodeId(outputPort)))
                {
                    SetConnectedNodeId(outputPort, string.Empty);
                }
            }
        }

        public void SavePosition()
        {
            NodeProperty.FindPropertyRelative(PositionPropertyName).vector2Value = GetPosition().position;
        }

        public void ShowWarnings(IReadOnlyCollection<string> warnings)
        {
            _warningLabel.text = string.Join("\n", warnings);
            _warningLabel.style.display = warnings.Count > 0 ? DisplayStyle.Flex : DisplayStyle.None;
        }

        public static string CreateTitle(Type nodeType)
        {
            string name = nodeType.Name.Replace("Dialogue", string.Empty).Replace("Node", string.Empty);
            return ObjectNames.NicifyVariableName(name);
        }

        private void BuildFields(object node)
        {
            foreach (var (field, property) in DialogueFields.Enumerate(NodeProperty, node.GetType()))
            {
                var output = field.GetCustomAttribute<DialogueOutputAttribute>();
                if (field.Name is IdPropertyName or PositionPropertyName)
                {
                    continue;
                }

                if (output != null && DialogueFields.IsList(field))
                {
                    AddOutputList(property, DialogueFields.GetElementType(field), output);
                }
                else if (output != null)
                {
                    AddOutputPort(output.Label, property.propertyPath, outputContainer);
                }
                else if (field.FieldType == typeof(LocalizedString))
                {
                    var (textField, footer) = CreateLocalizedText(property, ObjectNames.NicifyVariableName(field.Name), node is DialogueLineNode);
                    extensionContainer.Add(textField);
                    extensionContainer.Add(footer);
                }
                else
                {
                    var propertyField = new PropertyField(property);
                    propertyField.RegisterValueChangeCallback(_ => _onContentChanged());
                    extensionContainer.Add(propertyField);
                }
            }
        }

        private void AddOutputList(SerializedProperty listProperty, Type elementType, DialogueOutputAttribute output)
        {
            for (int elementIndex = 0; elementIndex < listProperty.arraySize; elementIndex++)
            {
                var row = new VisualElement { style = { flexDirection = FlexDirection.Row, alignItems = Align.Center } };
                VisualElement rowFooter = null;
                Port rowPort = null;
                foreach (var (field, property) in DialogueFields.Enumerate(listProperty.GetArrayElementAtIndex(elementIndex), elementType))
                {
                    if (field.FieldType == typeof(LocalizedString))
                    {
                        var (textField, footer) = CreateLocalizedText(property, output.Label, false);
                        row.Add(textField);
                        rowFooter = footer;
                    }
                    else if (field.IsDefined(typeof(DialogueOutputAttribute)))
                    {
                        rowPort = CreateOutputPort(string.Empty, property.propertyPath);
                        rowPort.portColor = ListPortColor;
                    }
                }

                int removedIndex = elementIndex;
                row.Add(new Button(() => RemoveListElement(listProperty, elementType, removedIndex)) { text = "x" });
                if (rowPort != null)
                {
                    row.Add(rowPort);
                }

                extensionContainer.Add(row);
                if (rowFooter != null)
                {
                    extensionContainer.Add(rowFooter);
                }
            }

            var addButton = new Button(() => AddListElement(listProperty, elementType)) { text = $"Add {output.Label.ToLowerInvariant()} option" };
            addButton.SetEnabled(listProperty.arraySize < output.MaxCount);
            extensionContainer.Add(addButton);
        }

        private (TextField Field, VisualElement Footer) CreateLocalizedText(SerializedProperty localizedProperty, string label, bool showWindowCount)
        {
            string propertyPath = localizedProperty.propertyPath;
            var hintLabel = new Label { style = { unityTextAlign = TextAnchor.MiddleRight, color = HintColor } };
            var textField = new TextField(label) { value = DialogueLocalization.GetText(localizedProperty), isDelayed = true, multiline = showWindowCount };
            textField.labelElement.style.minWidth = FieldLabelWidth;
            textField.style.flexGrow = 1f;
            textField.style.flexShrink = 1f;
            textField.style.whiteSpace = WhiteSpace.Normal;

            void RefreshHint(string text)
            {
                hintLabel.text = showWindowCount && _countWindows != null ? $"{_countWindows(text)} window(s)" : string.Empty;
            }

            void OnTextChanged(string text)
            {
                RefreshHint(text);
                _onContentChanged();
            }

            textField.RegisterValueChangedCallback(changeEvent =>
            {
                var property = _serializedObject.FindProperty(propertyPath);
                DialogueLocalization.SetText(property, CreateKeyHint(_serializedObject, NodeId, property.name), changeEvent.newValue);
                OnTextChanged(changeEvent.newValue);
            });

            var foldout = new Foldout { text = LocalizationFoldoutTitle, value = false };
            var localizedField = new PropertyField(localizedProperty, string.Empty);
            localizedField.RegisterValueChangeCallback(_ =>
            {
                string text = DialogueLocalization.GetText(_serializedObject.FindProperty(propertyPath));
                textField.SetValueWithoutNotify(text);
                OnTextChanged(text);
            });
            foldout.Add(localizedField);

            var footer = new VisualElement();
            footer.Add(foldout);
            footer.Add(hintLabel);
            RefreshHint(textField.value);
            return (textField, footer);
        }

        private void AddOutputPort(string portName, string propertyPath, VisualElement container)
        {
            container.Add(CreateOutputPort(portName, propertyPath));
        }

        private Port CreateOutputPort(string portName, string propertyPath)
        {
            var port = InstantiatePort(Orientation.Horizontal, Direction.Output, Port.Capacity.Single, typeof(bool));
            port.portName = portName;
            port.userData = propertyPath;
            _outputPorts.Add(port);
            return port;
        }

        private void AddListElement(SerializedProperty listProperty, Type elementType)
        {
            listProperty.arraySize++;
            foreach (var (field, property) in DialogueFields.Enumerate(listProperty.GetArrayElementAtIndex(listProperty.arraySize - 1), elementType))
            {
                if (field.FieldType == typeof(LocalizedString))
                {
                    DialogueLocalization.Clear(property);
                }
                else if (field.FieldType == typeof(string))
                {
                    property.stringValue = string.Empty;
                }
            }

            _serializedObject.ApplyModifiedProperties();
            _onStructureChanged();
        }

        private void RemoveListElement(SerializedProperty listProperty, Type elementType, int elementIndex)
        {
            DialogueLocalization.RemoveOwnedEntries(listProperty.GetArrayElementAtIndex(elementIndex), elementType, CreateOwnedKeyPrefix(_serializedObject));
            listProperty.DeleteArrayElementAtIndex(elementIndex);
            _serializedObject.ApplyModifiedProperties();
            _onStructureChanged();
        }

        private SerializedProperty FindPortProperty(Port outputPort)
        {
            var portProperty = _serializedObject.FindProperty((string)outputPort.userData);
            Debug.Assert(portProperty != null, $"Port property {outputPort.userData} is missing on node {NodeId}.");
            return portProperty;
        }
    }
}
