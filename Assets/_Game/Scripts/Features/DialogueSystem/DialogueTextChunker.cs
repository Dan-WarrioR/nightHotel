using System;
using System.Collections.Generic;

namespace NightHotel.Features.DialogueSystem
{
    public static class DialogueTextChunker
    {
        public static List<string> Split(string text, Func<string, bool> fits)
        {
            var chunks = new List<string>();
            if (string.IsNullOrWhiteSpace(text))
            {
                return chunks;
            }

            string chunk = string.Empty;
            foreach (string sentence in SplitSentences(text))
            {
                string joined = Join(chunk, sentence);
                if (fits(joined))
                {
                    chunk = joined;
                    continue;
                }

                AddChunk(chunks, chunk);
                chunk = fits(sentence) ? sentence : SplitLongSentence(sentence, fits, chunks);
            }

            AddChunk(chunks, chunk);
            return chunks;
        }

        private static string SplitLongSentence(string sentence, Func<string, bool> fits, List<string> chunks)
        {
            var words = new List<string>(sentence.Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            var chunkWords = new List<string>();
            foreach (string word in words)
            {
                chunkWords.Add(word);
                while (chunkWords.Count > 1 && !fits(string.Join(" ", chunkWords)))
                {
                    int flushedCount = FindBreakCount(chunkWords, chunkWords.Count - 1);
                    chunks.Add(string.Join(" ", chunkWords.GetRange(0, flushedCount)));
                    chunkWords.RemoveRange(0, flushedCount);
                }
            }

            return string.Join(" ", chunkWords);
        }

        private static int FindBreakCount(List<string> words, int candidateCount)
        {
            for (int wordIndex = candidateCount - 1; wordIndex > 0; wordIndex--)
            {
                if (IsClauseBreakAfter(words, wordIndex))
                {
                    return wordIndex + 1;
                }
            }

            return candidateCount;
        }

        private static bool IsClauseBreakAfter(List<string> words, int wordIndex)
        {
            string word = words[wordIndex];
            char lastCharacter = word[^1];
            if (lastCharacter is ',' or ';' or ':')
            {
                return true;
            }

            return wordIndex + 1 < words.Count && IsDash(words[wordIndex + 1]);
        }

        private static bool IsDash(string word)
        {
            return word is "—" or "–" or "-";
        }

        private static IEnumerable<string> SplitSentences(string text)
        {
            int sentenceStart = 0;
            for (int characterIndex = 0; characterIndex < text.Length; characterIndex++)
            {
                if (!IsSentenceEnd(text[characterIndex]))
                {
                    continue;
                }

                while (characterIndex + 1 < text.Length && IsSentenceEnd(text[characterIndex + 1]))
                {
                    characterIndex++;
                }

                if (characterIndex + 1 < text.Length && !char.IsWhiteSpace(text[characterIndex + 1]))
                {
                    continue;
                }

                string sentence = text.Substring(sentenceStart, characterIndex + 1 - sentenceStart).Trim();
                if (sentence.Length > 0)
                {
                    yield return sentence;
                }

                sentenceStart = characterIndex + 1;
            }

            string tail = text.Substring(sentenceStart).Trim();
            if (tail.Length > 0)
            {
                yield return tail;
            }
        }

        private static bool IsSentenceEnd(char character)
        {
            return character is '.' or '!' or '?' or '…';
        }

        private static string Join(string chunk, string sentence)
        {
            return chunk.Length == 0 ? sentence : chunk + " " + sentence;
        }

        private static void AddChunk(List<string> chunks, string chunk)
        {
            if (chunk.Length > 0)
            {
                chunks.Add(chunk);
            }
        }
    }
}
