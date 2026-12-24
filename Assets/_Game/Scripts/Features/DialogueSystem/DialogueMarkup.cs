using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace NightHotel.Features.DialogueSystem
{
    public sealed class DialogueMarkup
    {
        [Flags]
        public enum Effect
        {
            None = 0,
            Shake = 1 << 0,
            Wave = 1 << 1,
            Float = 1 << 2,
            Glitch = 1 << 3,
            Blink = 1 << 4,
            Whisper = 1 << 5,
            Shout = 1 << 6,
        }

        private readonly struct Token
        {
            public string Text { get; }
            public char Character { get; }
            public string Name { get; }
            public string Value { get; }
            public bool IsClosing { get; }
            public bool IsTag => Name != null;

            public Token(char character)
            {
                Text = null;
                Character = character;
                Name = null;
                Value = null;
                IsClosing = false;
            }

            public Token(string text, string name, string value, bool isClosing)
            {
                Text = text;
                Character = default;
                Name = name;
                Value = value;
                IsClosing = isClosing;
            }
        }

        private const string PauseTag = "pause";
        private const string WhisperSize = "<size=75%>";
        private const string ShoutSize = "<size=135%>";
        private const string SizeClose = "</size>";
        private static readonly Dictionary<string, Effect> EffectTags = new()
        {
            { "shake", Effect.Shake },
            { "wave", Effect.Wave },
            { "float", Effect.Float },
            { "glitch", Effect.Glitch },
            { "blink", Effect.Blink },
            { "whisper", Effect.Whisper },
            { "shout", Effect.Shout },
        };

        public string DisplayText { get; }
        public IReadOnlyList<Effect> CharacterEffects { get; }
        public IReadOnlyList<float> PausesBefore { get; }

        private DialogueMarkup(string displayText, IReadOnlyList<Effect> characterEffects, IReadOnlyList<float> pausesBefore)
        {
            DisplayText = displayText;
            CharacterEffects = characterEffects;
            PausesBefore = pausesBefore;
        }

        public static DialogueMarkup Parse(string markup)
        {
            var display = new StringBuilder(markup.Length);
            var characterEffects = new List<Effect>(markup.Length);
            var pausesBefore = new List<float>(markup.Length);
            var effectDepths = new Dictionary<Effect, int>();
            var activeEffects = Effect.None;
            float pendingPause = 0f;
            foreach (var token in Tokenize(markup))
            {
                if (!token.IsTag)
                {
                    display.Append(token.Character);
                    characterEffects.Add(activeEffects);
                    pausesBefore.Add(pendingPause);
                    pendingPause = 0f;
                }
                else if (token.Name == PauseTag)
                {
                    pendingPause += token.IsClosing ? 0f : ParseSeconds(token.Value);
                }
                else if (EffectTags.TryGetValue(token.Name, out var effect))
                {
                    activeEffects = UpdateEffect(effectDepths, activeEffects, effect, token.IsClosing);
                    AppendSizeTag(display, effect, token.IsClosing);
                }
                else
                {
                    display.Append(token.Text);
                }
            }

            return new DialogueMarkup(display.ToString(), characterEffects, pausesBefore);
        }

        public static List<string> Rebalance(IReadOnlyList<string> markupChunks)
        {
            var balancedChunks = new List<string>(markupChunks.Count);
            var openTags = new List<Token>();
            foreach (string chunk in markupChunks)
            {
                var balanced = new StringBuilder();
                foreach (var openTag in openTags)
                {
                    balanced.Append(openTag.Text);
                }

                balanced.Append(chunk);
                foreach (var token in Tokenize(chunk))
                {
                    if (!token.IsTag || token.Name == PauseTag)
                    {
                        continue;
                    }

                    if (!token.IsClosing)
                    {
                        openTags.Add(token);
                        continue;
                    }

                    string closedName = token.Name;
                    int openIndex = openTags.FindLastIndex(openTag => openTag.Name == closedName);
                    if (openIndex >= 0)
                    {
                        openTags.RemoveAt(openIndex);
                    }
                }

                for (int tagIndex = openTags.Count - 1; tagIndex >= 0; tagIndex--)
                {
                    balanced.Append("</").Append(openTags[tagIndex].Name).Append('>');
                }

                balancedChunks.Add(balanced.ToString());
            }

            return balancedChunks;
        }

        private static Effect UpdateEffect(Dictionary<Effect, int> effectDepths, Effect activeEffects, Effect effect, bool isClosing)
        {
            effectDepths.TryGetValue(effect, out int depth);
            depth = Math.Max(0, depth + (isClosing ? -1 : 1));
            effectDepths[effect] = depth;
            return depth > 0 ? activeEffects | effect : activeEffects & ~effect;
        }

        private static void AppendSizeTag(StringBuilder display, Effect effect, bool isClosing)
        {
            if (effect is not (Effect.Whisper or Effect.Shout))
            {
                return;
            }

            display.Append(isClosing ? SizeClose : effect == Effect.Whisper ? WhisperSize : ShoutSize);
        }

        private static IEnumerable<Token> Tokenize(string markup)
        {
            int index = 0;
            while (index < markup.Length)
            {
                int closeIndex = markup[index] == '<' ? markup.IndexOf('>', index + 1) : -1;
                if (closeIndex <= index + 1)
                {
                    yield return new Token(markup[index]);
                    index++;
                    continue;
                }

                string body = markup.Substring(index + 1, closeIndex - index - 1);
                bool isClosing = body.StartsWith("/", StringComparison.Ordinal);
                string nameAndValue = isClosing ? body.Substring(1) : body;
                int equalsIndex = nameAndValue.IndexOf('=');
                string name = (equalsIndex >= 0 ? nameAndValue.Substring(0, equalsIndex) : nameAndValue).Trim().ToLowerInvariant();
                string value = equalsIndex >= 0 ? nameAndValue.Substring(equalsIndex + 1).Trim() : string.Empty;
                yield return new Token(markup.Substring(index, closeIndex + 1 - index), name, value, isClosing);
                index = closeIndex + 1;
            }
        }

        private static float ParseSeconds(string value)
        {
            return float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float seconds) ? Math.Max(0f, seconds) : 0f;
        }
    }
}
