using System.Collections.Generic;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.Environment
{
    public sealed class RoomNumberPlate : MonoBehaviour
    {
        private const string DigitNamePrefix = "Digit_";
        private const string GeneratedRootName = "GeneratedDigits";
        private const int DigitCount = 10;
        private const char FirstDigit = '0';
        private const char LastDigit = '9';

        [SerializeField, Required] private Transform numberAnchor;
        [SerializeField, Required] private GameObject digitSet;
        [SerializeField] private string number = "101";
        [SerializeField, Range(0f, 0.02f)] private float spacing = 0.005f;
        [SerializeField, Range(0.2f, 3f)] private float digitScale = 1f;
        [SerializeField, HideInInspector] private GameObject generatedRoot;
        [SerializeField, HideInInspector] private string builtLayout = string.Empty;

#if UNITY_EDITOR
        private void OnValidate()
        {
            UnityEditor.EditorApplication.delayCall -= RebuildIfChanged;
            UnityEditor.EditorApplication.delayCall += RebuildIfChanged;
        }

        private void RebuildIfChanged()
        {
            if (!this || UnityEditor.PrefabUtility.IsPartOfPrefabAsset(this) || Application.isPlaying)
            {
                return;
            }

            string layout = CurrentLayout();
            if (generatedRoot && layout == builtLayout)
            {
                return;
            }

            Rebuild();
            builtLayout = layout;
            UnityEditor.EditorUtility.SetDirty(this);
            if (gameObject.scene.IsValid())
            {
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(gameObject.scene);
            }
        }

        private string CurrentLayout()
        {
            string anchorId = numberAnchor ? numberAnchor.name : string.Empty;
            string setId = digitSet ? digitSet.name : string.Empty;
            return $"{number}|{spacing}|{digitScale}|{anchorId}|{setId}";
        }

        private void Rebuild()
        {
            Clear();
            if (!numberAnchor || !digitSet || string.IsNullOrWhiteSpace(number))
            {
                return;
            }

            var digitTemplates = CollectDigitTemplates();
            if (digitTemplates == null)
            {
                return;
            }

            var placed = new List<(Transform template, float width)>();
            float totalWidth = 0f;
            foreach (char character in number)
            {
                if (character < FirstDigit || character > LastDigit)
                {
                    Debug.LogWarning($"{name}: '{character}' is not a digit and is skipped in room number '{number}'.", this);
                    continue;
                }

                var template = digitTemplates[character - FirstDigit];
                float width = DigitBounds(template).size.x * digitScale;
                placed.Add((template, width));
                totalWidth += width;
            }

            if (placed.Count == 0)
            {
                return;
            }

            generatedRoot = new GameObject(GeneratedRootName);
            generatedRoot.transform.SetParent(numberAnchor, false);
            totalWidth += spacing * (placed.Count - 1);
            float cursor = totalWidth * 0.5f;
            foreach (var (template, width) in placed)
            {
                CreateDigit(template, cursor - width * 0.5f);
                cursor -= width + spacing;
            }
        }

        private Transform[] CollectDigitTemplates()
        {
            var templates = new Transform[DigitCount];
            for (int digit = 0; digit < DigitCount; digit++)
            {
                var template = digitSet.transform.Find(DigitNamePrefix + digit);
                Debug.Assert(template, $"{name}: digit set {digitSet.name} has no child {DigitNamePrefix}{digit}.", this);
                if (!template || !template.TryGetComponent(out MeshFilter filter) || !filter.sharedMesh)
                {
                    return null;
                }

                templates[digit] = template;
            }

            return templates;
        }

        private static Bounds DigitBounds(Transform template)
        {
            return template.GetComponent<MeshFilter>().sharedMesh.bounds;
        }

        private void CreateDigit(Transform template, float center)
        {
            var meshBounds = DigitBounds(template);
            var digit = new GameObject(template.name);
            digit.transform.SetParent(generatedRoot.transform, false);
            digit.transform.localScale = Vector3.one * digitScale;
            digit.transform.localPosition = new Vector3(center - meshBounds.center.x * digitScale, -meshBounds.center.y * digitScale, 0f);
            var meshRenderer = digit.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = template.GetComponent<MeshRenderer>().sharedMaterial;
            digit.AddComponent<MeshFilter>().sharedMesh = template.GetComponent<MeshFilter>().sharedMesh;
        }

        private void Clear()
        {
            if (generatedRoot)
            {
                DestroyImmediate(generatedRoot);
            }

            generatedRoot = null;
            if (!numberAnchor)
            {
                return;
            }

            var stray = numberAnchor.Find(GeneratedRootName);
            while (stray)
            {
                DestroyImmediate(stray.gameObject);
                stray = numberAnchor.Find(GeneratedRootName);
            }
        }
#endif
    }
}
