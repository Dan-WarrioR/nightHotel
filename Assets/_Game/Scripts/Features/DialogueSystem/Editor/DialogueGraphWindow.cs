using NightHotel.GameData.DialogueSystem;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;
using UnityEngine.UIElements;

namespace NightHotel.Features.DialogueSystem.Editor
{
    public sealed class DialogueGraphWindow : EditorWindow
    {
        private const string WindowPrefabFilter = "t:Prefab DialogueWindow";

        [SerializeField] private Dialogue dialogue;

        private DialogueGraphView _graphView;
        private DialogueWindow _measuringWindow;

        [OnOpenAsset]
        public static bool OnOpenAsset(EntityId entityId, int line)
        {
            if (EditorUtility.EntityIdToObject(entityId) is not Dialogue openedDialogue)
            {
                return false;
            }

            Open(openedDialogue);
            return true;
        }

        public static void Open(Dialogue openedDialogue)
        {
            var window = GetWindow<DialogueGraphWindow>();
            window.dialogue = openedDialogue;
            window.BuildGraph();
            window.Focus();
        }

        private void OnEnable()
        {
            Undo.undoRedoPerformed += OnUndoRedo;
        }

        private void OnDisable()
        {
            Undo.undoRedoPerformed -= OnUndoRedo;
            if (_measuringWindow)
            {
                DestroyImmediate(_measuringWindow.gameObject);
            }
        }

        private void CreateGUI()
        {
            BuildGraph();
        }

        private void BuildGraph()
        {
            rootVisualElement.Clear();
            _graphView = null;
            if (!dialogue)
            {
                titleContent = new GUIContent("Dialogue");
                rootVisualElement.Add(new Label("Double-click a Dialogue asset to edit it."));
                return;
            }

            titleContent = new GUIContent(dialogue.name);
            _graphView = new DialogueGraphView(new SerializedObject(dialogue), CountWindows);
            _graphView.StretchToParentSize();
            rootVisualElement.Add(_graphView);
        }

        private int CountWindows(string text)
        {
            if (!_measuringWindow)
            {
                _measuringWindow = CreateMeasuringWindow();
            }

            return _measuringWindow ? _measuringWindow.SplitToFit(text ?? string.Empty).Count : 0;
        }

        private static DialogueWindow CreateMeasuringWindow()
        {
            foreach (string guid in AssetDatabase.FindAssets(WindowPrefabFilter))
            {
                var prefab = AssetDatabase.LoadAssetAtPath<DialogueWindow>(AssetDatabase.GUIDToAssetPath(guid));
                if (!prefab)
                {
                    continue;
                }

                var instance = Instantiate(prefab);
                foreach (var child in instance.GetComponentsInChildren<Transform>(true))
                {
                    child.gameObject.hideFlags = HideFlags.HideAndDontSave;
                }

                return instance;
            }

            return null;
        }

        private void OnUndoRedo()
        {
            if (_graphView == null)
            {
                return;
            }

            if (!dialogue)
            {
                BuildGraph();
                return;
            }

            _graphView.Rebuild();
        }
    }
}
