using Sirenix.OdinInspector.Editor;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace NightHotel.Features.Characters.Expressions.Editor
{
    [CustomEditor(typeof(CharacterExpressions))]
    public sealed class CharacterExpressionsEditor : OdinEditor
    {
        private const int ButtonColumns = 3;
        private const float ButtonHeight = 28f;
        private const string NeutralLabel = "Neutral";
        private static readonly Color ActiveButtonColor = new(0.45f, 0.85f, 1f);

        private static CharacterExpressions _previewTarget;
        private static float[] _previewOriginalWeights;

        public override void OnInspectorGUI()
        {
            base.OnInspectorGUI();
            var expressions = (CharacterExpressions)target;
            EditorGUILayout.Space();
            if (EditorUtility.IsPersistent(expressions))
            {
                EditorGUILayout.HelpBox("Open the prefab or place it in a scene to preview emotions.", MessageType.Info);
                return;
            }

            if (expressions.FaceRenderer == null)
            {
                return;
            }

            EditorGUILayout.LabelField(Application.isPlaying ? "Emotions" : "Emotions (Preview)", EditorStyles.boldLabel);
            var presets = expressions.QuickPresets;
            int buttonCount = presets.Count + 1;
            for (int rowStart = 0; rowStart < buttonCount; rowStart += ButtonColumns)
            {
                EditorGUILayout.BeginHorizontal();
                int rowEnd = Mathf.Min(rowStart + ButtonColumns, buttonCount);
                for (int buttonIndex = rowStart; buttonIndex < rowEnd; buttonIndex++)
                {
                    var preset = buttonIndex == 0 ? null : presets[buttonIndex - 1];
                    if (buttonIndex == 0 || preset != null)
                    {
                        DrawPresetButton(expressions, preset);
                    }
                }

                EditorGUILayout.EndHorizontal();
            }
        }

        private static void DrawPresetButton(CharacterExpressions expressions, EmotionPreset preset)
        {
            var previousColor = GUI.backgroundColor;
            if (preset == expressions.CurrentPreset)
            {
                GUI.backgroundColor = ActiveButtonColor;
            }

            bool isClicked = GUILayout.Button(preset == null ? NeutralLabel : preset.name, GUILayout.Height(ButtonHeight));
            GUI.backgroundColor = previousColor;
            if (!isClicked)
            {
                return;
            }

            if (Application.isPlaying)
            {
                if (preset == null)
                {
                    expressions.ClearEmotion();
                }
                else
                {
                    expressions.Play(preset);
                }
            }
            else if (preset == null)
            {
                StopPreview();
            }
            else
            {
                StartPreview(expressions, preset);
            }
        }

        private static void StartPreview(CharacterExpressions expressions, EmotionPreset preset)
        {
            if (_previewTarget != expressions)
            {
                StopPreview();
                var faceRenderer = expressions.FaceRenderer;
                _previewOriginalWeights = new float[faceRenderer.sharedMesh.blendShapeCount];
                for (int shapeIndex = 0; shapeIndex < _previewOriginalWeights.Length; shapeIndex++)
                {
                    _previewOriginalWeights[shapeIndex] = faceRenderer.GetBlendShapeWeight(shapeIndex);
                }

                _previewTarget = expressions;
                EditorSceneManager.sceneSaving += OnSceneSaving;
                PrefabStage.prefabSaving += OnPrefabSaving;
                EditorApplication.playModeStateChanged += OnPlayModeStateChanged;
                AssemblyReloadEvents.beforeAssemblyReload += StopPreview;
            }

            expressions.ApplyInstant(preset);
            SceneView.RepaintAll();
        }

        private static void StopPreview()
        {
            EditorSceneManager.sceneSaving -= OnSceneSaving;
            PrefabStage.prefabSaving -= OnPrefabSaving;
            EditorApplication.playModeStateChanged -= OnPlayModeStateChanged;
            AssemblyReloadEvents.beforeAssemblyReload -= StopPreview;
            if (_previewTarget != null && _previewTarget.FaceRenderer != null)
            {
                _previewTarget.ApplyInstant(null);
                var faceRenderer = _previewTarget.FaceRenderer;
                for (int shapeIndex = 0; shapeIndex < _previewOriginalWeights.Length; shapeIndex++)
                {
                    faceRenderer.SetBlendShapeWeight(shapeIndex, _previewOriginalWeights[shapeIndex]);
                }

                SceneView.RepaintAll();
            }

            _previewTarget = null;
            _previewOriginalWeights = null;
        }

        private static void OnSceneSaving(Scene scene, string path)
        {
            StopPreview();
        }

        private static void OnPrefabSaving(GameObject prefabRoot)
        {
            StopPreview();
        }

        private static void OnPlayModeStateChanged(PlayModeStateChange stateChange)
        {
            if (stateChange == PlayModeStateChange.ExitingEditMode)
            {
                StopPreview();
            }
        }
    }
}
