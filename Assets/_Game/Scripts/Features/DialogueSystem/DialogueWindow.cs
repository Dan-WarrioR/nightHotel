using System.Collections.Generic;
using NightHotel.GameData.DialogueSystem;
using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem
{
    [RequireComponent(typeof(DialogueWindowMotion))]
    public sealed class DialogueWindow : MonoBehaviour
    {
        private const string LineProbe = "Ag";
        private const string TwoLineProbe = "Ag\nAg";
        private const float LineHeightTolerance = 0.05f;

        [SerializeField, Required, FoldoutGroup("References")] private DialogueWindowMotion motion;
        [SerializeField, Required, FoldoutGroup("References")] private TMP_Text text;
        [SerializeField, Required, FoldoutGroup("References")] private DialogueTextAnimator textAnimator;
        [SerializeField, BoxGroup("Layout")] private float maxTextWidth = 1.6f;
        [SerializeField, BoxGroup("Layout"), Range(1, 4)] private int maxLines = 2;
        [SerializeField, BoxGroup("Style")] private Color narratorColor = new(0.85f, 0.86f, 0.9f);
        [SerializeField, BoxGroup("Style"), Range(0f, 1f)] private float gradientHighlight = 0.6f;

        public bool IsRevealing => textAnimator.IsRevealing;

#if UNITY_EDITOR
        private void OnValidate()
        {
            motion ??= GetComponent<DialogueWindowMotion>();
        }
#endif

        public void Show(DialogueCharacter speaker, string markupText, Transform anchor, DialogueWindowPlacement placement, Transform view)
        {
            gameObject.SetActive(true);
            Color baseColor = speaker ? speaker.Color : narratorColor;
            Color highlightColor = Color.Lerp(baseColor, Color.white, gradientHighlight);
            text.colorGradient = new VertexGradient(highlightColor, highlightColor, baseColor, baseColor);
            var markup = DialogueMarkup.Parse(markupText);
            Vector2 preferredSize = text.GetPreferredValues(markup.DisplayText, maxTextWidth, 0f);
            Vector2 textSize = new(Mathf.Min(preferredSize.x, maxTextWidth), preferredSize.y);
            text.rectTransform.sizeDelta = textSize;

            motion.SetBounds(Vector2.zero, textSize);
            motion.Attach(anchor, placement, view);
            textAnimator.Play(markup);
        }

        public List<string> SplitToFit(string markupText)
        {
            float singleLineHeight = text.GetPreferredValues(LineProbe, maxTextWidth, 0f).y;
            float lineAdvance = text.GetPreferredValues(TwoLineProbe, maxTextWidth, 0f).y - singleLineHeight;
            float maxHeight = singleLineHeight + lineAdvance * (maxLines - 1) + singleLineHeight * LineHeightTolerance;
            var chunks = DialogueTextChunker.Split(markupText, candidate => text.GetPreferredValues(DialogueMarkup.Parse(candidate).DisplayText, maxTextWidth, 0f).y <= maxHeight);
            return DialogueMarkup.Rebalance(chunks);
        }

        public void CompleteReveal()
        {
            textAnimator.Complete();
        }

        public void SetAudible(bool isAudible)
        {
            textAnimator.IsPaused = !isAudible;
            textAnimator.SetFaded(!isAudible);
        }

        public void Close(DialogueLetterPhysics letterPhysics)
        {
            if (!gameObject.activeSelf)
            {
                return;
            }

            letterPhysics.Drop(text);
            gameObject.SetActive(false);
        }
    }
}
