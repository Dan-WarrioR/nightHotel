using Sirenix.OdinInspector;
using TMPro;
using UnityEngine;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialogueTextAnimator : MonoBehaviour
    {
        private const int VerticesPerCharacter = 4;
        private const float BackEaseStrength = 2.2f;
        private const float FloatDriftRatio = 0.5f;
        private const float AlphaSettleThreshold = 0.001f;
        private const float ShakeSpeed = 22f;
        private const float WaveSpacing = 0.45f;
        private const float FloatSpeed = 1.6f;
        private const float FloatTilt = 8f;
        private const float GlitchChance = 0.12f;
        private const float GlitchInterval = 0.08f;
        private const float BlinkMinAlpha = 0.25f;
        private const float WhisperShrinkDuration = 3f;
        private const float FadeSpeed = 4f;
        private const DialogueMarkup.Effect LoopingEffects = DialogueMarkup.Effect.Shake | DialogueMarkup.Effect.Wave | DialogueMarkup.Effect.Float
            | DialogueMarkup.Effect.Glitch | DialogueMarkup.Effect.Blink | DialogueMarkup.Effect.Whisper;

        [SerializeField, Required, FoldoutGroup("References")] private TMP_Text text;
        [SerializeField, BoxGroup("Reveal")] private float charactersPerSecond = 35f;
        [SerializeField, BoxGroup("Reveal")] private float letterAppearDuration = 0.2f;
        [SerializeField, BoxGroup("Reveal")] private float letterRiseHeight = 0.08f;
        [SerializeField, BoxGroup("Effects")] private float shakeAmount = 0.012f;
        [SerializeField, BoxGroup("Effects")] private float waveHeight = 0.025f;
        [SerializeField, BoxGroup("Effects")] private float waveSpeed = 6f;
        [SerializeField, BoxGroup("Effects")] private float floatHeight = 0.02f;
        [SerializeField, BoxGroup("Effects")] private float glitchAmount = 0.05f;
        [SerializeField, BoxGroup("Effects")] private float blinkSpeed = 5f;
        [SerializeField, BoxGroup("Effects"), Range(0f, 0.5f)] private float whisperShrink = 0.15f;
        [SerializeField, BoxGroup("Effects"), Range(0f, 1f)] private float fadedAlpha = 0.2f;

        public bool IsRevealing { get; private set; }
        public bool IsPaused { get; set; }

        private TMP_MeshInfo[] _sourceMeshInfo;
        private DialogueMarkup _markup;
        private float[] _appearTimes = System.Array.Empty<float>();
        private float _time;
        private float _revealEndTime;
        private float _alpha = 1f;
        private float _targetAlpha = 1f;
        private bool _hasLoopingEffects;

#if UNITY_EDITOR
        private void OnValidate()
        {
            text ??= GetComponent<TMP_Text>();
        }
#endif

        public void Play(DialogueMarkup markup)
        {
            _markup = markup;
            text.text = markup.DisplayText;
            text.ForceMeshUpdate();
            var textInfo = text.textInfo;
            _sourceMeshInfo = textInfo.CopyMeshInfoVertexData();
            CalculateAppearTimes(textInfo.characterCount);
            _time = 0f;
            _alpha = 1f;
            _targetAlpha = 1f;
            IsPaused = false;
            IsRevealing = true;
            ApplyFrame();
        }

        public void Complete()
        {
            if (!IsRevealing)
            {
                return;
            }

            _time = Mathf.Max(_time, _revealEndTime);
            IsRevealing = false;
            ApplyFrame();
        }

        public void SetFaded(bool isFaded)
        {
            _targetAlpha = isFaded ? fadedAlpha : 1f;
        }

        private void LateUpdate()
        {
            if (_markup == null)
            {
                return;
            }

            if (!IsPaused)
            {
                _time += Time.deltaTime;
            }

            bool isAlphaSettled = Mathf.Abs(_alpha - _targetAlpha) <= AlphaSettleThreshold;
            _alpha = Mathf.MoveTowards(_alpha, _targetAlpha, FadeSpeed * Time.deltaTime);
            if (!IsRevealing && !_hasLoopingEffects && isAlphaSettled)
            {
                return;
            }

            ApplyFrame();
            if (IsRevealing && _time >= _revealEndTime)
            {
                IsRevealing = false;
            }
        }

        private void OnDisable()
        {
            IsRevealing = false;
            _markup = null;
        }

        private void CalculateAppearTimes(int characterCount)
        {
            if (_appearTimes.Length < characterCount)
            {
                _appearTimes = new float[characterCount];
            }

            float secondsPerCharacter = 1f / Mathf.Max(charactersPerSecond, Mathf.Epsilon);
            float appearTime = 0f;
            _hasLoopingEffects = false;
            for (int characterIndex = 0; characterIndex < characterCount; characterIndex++)
            {
                appearTime += GetPause(characterIndex);
                _appearTimes[characterIndex] = appearTime;
                appearTime += secondsPerCharacter;
                _hasLoopingEffects |= (GetEffects(characterIndex) & LoopingEffects) != 0;
            }

            _revealEndTime = appearTime + letterAppearDuration;
        }

        private void ApplyFrame()
        {
            var textInfo = text.textInfo;
            for (int characterIndex = 0; characterIndex < textInfo.characterCount; characterIndex++)
            {
                TMP_CharacterInfo characterInfo = textInfo.characterInfo[characterIndex];
                if (characterInfo.isVisible)
                {
                    AnimateCharacter(textInfo, characterInfo, characterIndex);
                }
            }

            text.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices | TMP_VertexDataUpdateFlags.Colors32);
        }

        private void AnimateCharacter(TMP_TextInfo textInfo, TMP_CharacterInfo characterInfo, int characterIndex)
        {
            var effects = GetEffects(characterIndex);
            float age = _time - _appearTimes[characterIndex];
            float progress = Mathf.Clamp01(age / letterAppearDuration);
            float appear = 1f - Mathf.Pow(1f - progress, 3f);
            float scale = Has(effects, DialogueMarkup.Effect.Shout) ? EaseOutBack(progress) : appear;
            if (Has(effects, DialogueMarkup.Effect.Whisper))
            {
                scale *= 1f - whisperShrink * Mathf.Clamp01(age / WhisperShrinkDuration);
            }

            Vector3 offset = Vector3.up * (letterRiseHeight * (1f - appear)) + CalculateEffectOffset(effects, characterIndex, out float tilt);
            WriteCharacter(textInfo, characterInfo, scale, offset, tilt, _alpha * CalculateEffectAlpha(effects, characterIndex));
        }

        private Vector3 CalculateEffectOffset(DialogueMarkup.Effect effects, int characterIndex, out float tilt)
        {
            Vector3 offset = Vector3.zero;
            tilt = 0f;
            if (Has(effects, DialogueMarkup.Effect.Shake))
            {
                float noiseTime = _time * ShakeSpeed;
                offset.x += (Mathf.PerlinNoise(noiseTime, characterIndex * 7.3f) - 0.5f) * 2f * shakeAmount;
                offset.y += (Mathf.PerlinNoise(characterIndex * 3.1f, noiseTime) - 0.5f) * 2f * shakeAmount;
            }

            if (Has(effects, DialogueMarkup.Effect.Wave))
            {
                offset.y += Mathf.Sin(_time * waveSpeed - characterIndex * WaveSpacing) * waveHeight;
            }

            if (Has(effects, DialogueMarkup.Effect.Float))
            {
                float phase = _time * FloatSpeed + characterIndex * 0.7f;
                offset.y += Mathf.Sin(phase) * floatHeight;
                offset.x += Mathf.Sin(phase * 0.5f + characterIndex * 1.3f) * floatHeight * FloatDriftRatio;
                tilt = Mathf.Sin(phase + characterIndex) * FloatTilt;
            }

            if (Has(effects, DialogueMarkup.Effect.Glitch) && IsGlitching(characterIndex, out int slot))
            {
                offset.x += (Hash(characterIndex + 17, slot) - 0.5f) * 2f * glitchAmount;
                offset.y += (Hash(characterIndex + 31, slot) - 0.5f) * 2f * glitchAmount;
            }

            return offset;
        }

        private float CalculateEffectAlpha(DialogueMarkup.Effect effects, int characterIndex)
        {
            float alpha = 1f;
            if (Has(effects, DialogueMarkup.Effect.Glitch) && IsGlitching(characterIndex, out _))
            {
                alpha *= 0.5f;
            }

            if (Has(effects, DialogueMarkup.Effect.Blink))
            {
                alpha *= Mathf.Lerp(BlinkMinAlpha, 1f, (Mathf.Sin(_time * blinkSpeed) + 1f) * 0.5f);
            }

            return alpha;
        }

        private bool IsGlitching(int characterIndex, out int slot)
        {
            slot = Mathf.FloorToInt(_time / GlitchInterval);
            return Hash(characterIndex, slot) < GlitchChance;
        }

        private void WriteCharacter(TMP_TextInfo textInfo, TMP_CharacterInfo characterInfo, float scale, Vector3 offset, float tilt, float alpha)
        {
            int materialIndex = characterInfo.materialReferenceIndex;
            int vertexIndex = characterInfo.vertexIndex;
            var sourceVertices = _sourceMeshInfo[materialIndex].vertices;
            var sourceColors = _sourceMeshInfo[materialIndex].colors32;
            var targetVertices = textInfo.meshInfo[materialIndex].vertices;
            var targetColors = textInfo.meshInfo[materialIndex].colors32;
            Vector3 center = (sourceVertices[vertexIndex] + sourceVertices[vertexIndex + 2]) * 0.5f;
            Quaternion rotation = Quaternion.Euler(0f, 0f, tilt);
            byte alphaScale = (byte)(Mathf.Clamp01(alpha) * byte.MaxValue);
            for (int cornerIndex = 0; cornerIndex < VerticesPerCharacter; cornerIndex++)
            {
                int cornerVertex = vertexIndex + cornerIndex;
                targetVertices[cornerVertex] = center + rotation * ((sourceVertices[cornerVertex] - center) * scale) + offset;
                Color32 sourceColor = sourceColors[cornerVertex];
                targetColors[cornerVertex] = new Color32(sourceColor.r, sourceColor.g, sourceColor.b, (byte)(sourceColor.a * alphaScale / byte.MaxValue));
            }
        }

        private static bool Has(DialogueMarkup.Effect effects, DialogueMarkup.Effect effect)
        {
            return (effects & effect) != 0;
        }

        private DialogueMarkup.Effect GetEffects(int characterIndex)
        {
            return characterIndex < _markup.CharacterEffects.Count ? _markup.CharacterEffects[characterIndex] : DialogueMarkup.Effect.None;
        }

        private float GetPause(int characterIndex)
        {
            return characterIndex < _markup.PausesBefore.Count ? _markup.PausesBefore[characterIndex] : 0f;
        }

        private static float EaseOutBack(float progress)
        {
            float shifted = progress - 1f;
            return 1f + (BackEaseStrength + 1f) * shifted * shifted * shifted + BackEaseStrength * shifted * shifted;
        }

        private static float Hash(int first, int second)
        {
            float value = Mathf.Sin(first * 12.9898f + second * 78.233f) * 43758.5453f;
            return value - Mathf.Floor(value);
        }
    }
}
