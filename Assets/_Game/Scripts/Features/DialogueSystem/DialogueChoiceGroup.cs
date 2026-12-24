using System;
using System.Collections.Generic;
using System.Threading;
using Cysharp.Threading.Tasks;
using NightHotel.GameData.DialogueSystem;
using Sirenix.OdinInspector;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem
{
    [RequireComponent(typeof(DialogueWindowMotion))]
    public sealed class DialogueChoiceGroup : MonoBehaviour
    {
        public const int PrimaryChoice = -1;

        [SerializeField, Required, FoldoutGroup("References")] private DialogueWindowMotion motion;
        [SerializeField, Required, FoldoutGroup("References")] private DialogueChoiceWindow choicePrefab;
        [SerializeField, BoxGroup("Layout")] private float spacing = 0.015f;

        private readonly List<DialogueChoiceWindow> _windows = new();

#if UNITY_EDITOR
        private void OnValidate()
        {
            motion ??= GetComponent<DialogueWindowMotion>();
        }
#endif

        public async UniTask<int> ChooseAsync(string primaryText, IReadOnlyList<string> optionalTexts, Transform anchor, DialogueWindowPlacement placement, Transform view, CancellationToken cancellationToken)
        {
            var chosen = new UniTaskCompletionSource<int>();
            gameObject.SetActive(true);
            Vector2 groupSize = AddWindow(0, primaryText, true, () => chosen.TrySetResult(PrimaryChoice), Vector2.zero);
            for (int optionIndex = 0; optionIndex < optionalTexts.Count; optionIndex++)
            {
                int chosenIndex = optionIndex;
                groupSize = AddWindow(optionIndex + 1, optionalTexts[optionIndex], false, () => chosen.TrySetResult(chosenIndex), groupSize);
            }

            motion.SetBounds(new Vector2(0f, -groupSize.y * 0.5f), groupSize);
            motion.Attach(anchor, placement, view);
            try
            {
                return await chosen.Task.AttachExternalCancellation(cancellationToken);
            }
            finally
            {
                foreach (var window in _windows)
                {
                    if (window)
                    {
                        window.Hide();
                    }
                }

                if (this)
                {
                    gameObject.SetActive(false);
                }
            }
        }

        private Vector2 AddWindow(int windowIndex, string text, bool isPrimary, Action onChosen, Vector2 groupSize)
        {
            while (_windows.Count <= windowIndex)
            {
                _windows.Add(Instantiate(choicePrefab, transform));
            }

            var window = _windows[windowIndex];
            Vector2 size = window.Show(text, isPrimary, onChosen);
            float top = groupSize.y > 0f ? -(groupSize.y + spacing) : 0f;
            window.transform.localPosition = new Vector3(0f, top - size.y * 0.5f, 0f);
            window.transform.localRotation = Quaternion.identity;
            return new Vector2(Mathf.Max(groupSize.x, size.x), -top + size.y);
        }
    }
}
