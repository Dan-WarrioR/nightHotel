using System.Collections.Generic;
using UnityEngine.Assertions;

namespace DanWRTools.DevConsole
{
    internal sealed class ConsoleArguments
    {
        public ConsoleArguments(IReadOnlyList<string> words, int firstArgumentIndex, ConsoleParsers parsers)
        {
            _words = words;
            _firstArgumentIndex = firstArgumentIndex;
            _parsers = parsers;
        }

        private readonly IReadOnlyList<string> _words;
        private readonly int _firstArgumentIndex;
        private readonly ConsoleParsers _parsers;

        public T Get<T>(int index)
        {
            int wordIndex = _firstArgumentIndex + index;
            Assert.IsTrue(index >= 0 && wordIndex < _words.Count, $"Argument index {index} is out of range.");

            string text = _words[wordIndex];
            ConsoleParameterParser<T> parser = _parsers.Get<T>();
            if (!parser.TryParse(text, out T value))
            {
                throw new ConsoleArgumentException($"'{text}' is not a valid {parser.TypeName} (argument {index + 1}).");
            }

            return value;
        }
    }
}
