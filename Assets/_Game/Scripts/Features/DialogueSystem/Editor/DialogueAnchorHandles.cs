using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem.Editor
{
    [InitializeOnLoad]
    public static class DialogueAnchorHandles
    {
        private const float HandleSizeFactor = 0.08f;

        private static readonly List<DialoguePresenter> Presenters = new();
        private static bool _isDirty = true;

        static DialogueAnchorHandles()
        {
            SceneView.duringSceneGui += OnSceneGui;
            EditorApplication.hierarchyChanged += MarkDirty;
        }

        private static void MarkDirty()
        {
            _isDirty = true;
        }

        private static void OnSceneGui(SceneView sceneView)
        {
            if (_isDirty)
            {
                Presenters.Clear();
                Presenters.AddRange(Object.FindObjectsByType<DialoguePresenter>(FindObjectsInactive.Exclude, FindObjectsSortMode.None));
                _isDirty = false;
            }

            foreach (var presenter in Presenters)
            {
                if (!presenter)
                {
                    continue;
                }

                foreach (var speaker in presenter.Speakers)
                {
                    DrawAnchorButton(speaker.Anchor, speaker.Character ? speaker.Character.Color : Color.white);
                }

                foreach (var namedAnchor in presenter.Anchors)
                {
                    DrawAnchorButton(namedAnchor.Anchor, Color.white);
                }
            }
        }

        private static void DrawAnchorButton(Transform anchor, Color color)
        {
            if (!anchor || Selection.activeTransform == anchor)
            {
                return;
            }

            Vector3 position = anchor.position;
            float size = HandleUtility.GetHandleSize(position) * HandleSizeFactor;
            Handles.color = color;
            if (Handles.Button(position, Quaternion.identity, size, size, Handles.SphereHandleCap))
            {
                Selection.activeTransform = anchor;
            }
        }
    }
}
