using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NightHotel.Core.HSM.Editor
{
    [CustomEditor(typeof(StateMachine))]
    public sealed class StateMachineEditor : UnityEditor.Editor
    {
        private const string ActiveColor = "#4CC764";
        private const string InactiveColor = "#888888";
        private const string ParallelSuffix = " <color=#888888>(parallel)</color>";

        private readonly List<State> _chainStates = new();
        private GUIStyle _rowStyle;

        public override bool RequiresConstantRepaint()
        {
            return Application.isPlaying;
        }

        public override void OnInspectorGUI()
        {
            if (!Application.isPlaying)
            {
                EditorGUILayout.HelpBox("Active states are shown in Play Mode.", MessageType.Info);
                return;
            }

            var stateMachine = (StateMachine)target;

            if (stateMachine.CurrentState == null)
            {
                EditorGUILayout.LabelField("No active state");
                return;
            }

            _rowStyle ??= new GUIStyle(EditorStyles.label) { richText = true };
            _chainStates.Clear();

            for (State state = stateMachine.CurrentState; state != null; state = state.ParentState)
            {
                _chainStates.Add(state);
            }

            int previousIndentLevel = EditorGUI.indentLevel;

            for (int i = _chainStates.Count - 1; i >= 0; i--)
            {
                DrawState(_chainStates[i], previousIndentLevel + _chainStates.Count - 1 - i, false, i == 0);
            }

            EditorGUI.indentLevel = previousIndentLevel;

            if (stateMachine.IsTransitioning)
            {
                EditorGUILayout.LabelField("Transitioning...", EditorStyles.miniLabel);
            }
        }

        private void DrawState(State state, int indentLevel, bool isParallel, bool isCurrentState)
        {
            EditorGUI.indentLevel = indentLevel;

            string color = state.IsActive ? ActiveColor : InactiveColor;
            string stateName = isCurrentState ? $"<b>{state.GetType().Name}</b>" : state.GetType().Name;
            string suffix = isParallel ? ParallelSuffix : string.Empty;
            EditorGUILayout.LabelField($"<color={color}>●</color> {stateName}{suffix}", _rowStyle);

            IReadOnlyList<State> subStates = state.SubStates;

            for (int i = 0; i < subStates.Count; i++)
            {
                DrawState(subStates[i], indentLevel + 1, true, false);
            }
        }
    }
}
