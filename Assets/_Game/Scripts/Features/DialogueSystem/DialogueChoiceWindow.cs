using System;
using NightHotel.Features.Characters;
using NightHotel.Features.Interaction;
using PrimeTween;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem
{
    [RequireComponent(typeof(BoxCollider))]
    public sealed class DialogueChoiceWindow : MonoBehaviour, IInteractable, IInteractionFocusListener
    {
        private const float ColliderThickness = 0.02f;
        private const float FocusTweenDuration = 0.12f;
        private const float HiddenScale = 0.01f;

        [SerializeField, Required, FoldoutGroup("References")] private SpriteRenderer background;
        [SerializeField, Required, FoldoutGroup("References")] private TMP_Text text;
        [SerializeField, Required, FoldoutGroup("References")] private BoxCollider boxCollider;
        [SerializeField, BoxGroup("Layout")] private Vector2 padding = new(0.04f, 0.022f);
        [SerializeField, BoxGroup("Layout")] private float maxTextWidth = 0.7f;
        [SerializeField, BoxGroup("Style")] private Color primaryColor = new(0.95f, 0.72f, 0.3f);
        [SerializeField, BoxGroup("Style")] private Color optionalColor = new(0.32f, 0.42f, 0.58f);
        [SerializeField, BoxGroup("Style"), Range(0.5f, 1f)] private float optionalScale = 0.85f;
        [SerializeField, BoxGroup("Style"), Range(1f, 1.5f)] private float focusScale = 1.08f;
        [SerializeField, BoxGroup("Style"), Range(0f, 1f)] private float focusBrightening = 0.3f;

        public bool CanInteract => _onChosen != null;

        private Action _onChosen;
        private Color _color;
        private float _baseScale;
        private Tween _scaleTween;

#if UNITY_EDITOR
        private void OnValidate()
        {
            boxCollider ??= GetComponent<BoxCollider>();
        }
#endif

        public Vector2 Show(string content, bool isPrimary, Action onChosen)
        {
            Debug.Assert(onChosen != null, "Choice callback is missing.", this);
            _scaleTween.Stop();
            gameObject.SetActive(true);
            transform.localScale = Vector3.one;
            _onChosen = onChosen;
            _color = isPrimary ? primaryColor : optionalColor;
            _baseScale = isPrimary ? 1f : optionalScale;
            background.color = _color;

            text.text = content;
            Vector2 preferredSize = text.GetPreferredValues(content, maxTextWidth, 0f);
            Vector2 textSize = new(Mathf.Min(preferredSize.x, maxTextWidth), preferredSize.y);
            text.rectTransform.sizeDelta = textSize;
            text.ForceMeshUpdate();
            Vector2 size = textSize + padding * 2f;
            background.size = size;
            boxCollider.size = new Vector3(size.x, size.y, ColliderThickness);

            transform.localScale = Vector3.one * HiddenScale;
            _scaleTween = Tween.Scale(transform, Vector3.one * _baseScale, FocusTweenDuration * 2f, Ease.OutBack);
            return size * _baseScale;
        }

        public void Hide()
        {
            _onChosen = null;
            _scaleTween.Stop();
            gameObject.SetActive(false);
        }

        public bool Interact(Character interactor)
        {
            var onChosen = _onChosen;
            if (onChosen == null)
            {
                return false;
            }

            onChosen();
            return true;
        }

        public void OnFocusStarted()
        {
            SetFocused(true);
        }

        public void OnFocusEnded()
        {
            SetFocused(false);
        }

        private void OnDestroy()
        {
            _scaleTween.Stop();
        }

        private void SetFocused(bool isFocused)
        {
            if (!gameObject.activeInHierarchy)
            {
                return;
            }

            background.color = isFocused ? Color.Lerp(_color, Color.white, focusBrightening) : _color;
            _scaleTween.Stop();
            float targetScale = isFocused ? _baseScale * focusScale : _baseScale;
            _scaleTween = Tween.Scale(transform, Vector3.one * targetScale, FocusTweenDuration);
        }
    }
}
