using System.Collections.Generic;
using System.Text;

namespace DanWRTools.DevConsole
{
    internal static class ConsoleInputSplitter
    {
        private const char CommandSeparator = ';';
        private const char PipeSeparator = '|';
        private const char Quote = '"';

        public static List<List<string>> Split(string input)
        {
            List<List<string>> commands = new();
            List<string> words = new();
            StringBuilder word = new();
            bool isQuoted = false;
            bool hasWord = false;

            foreach (char character in input)
            {
                if (character == Quote)
                {
                    isQuoted = !isQuoted;
                    hasWord = true;
                }
                else if (isQuoted)
                {
                    word.Append(character);
                }
                else if (char.IsWhiteSpace(character))
                {
                    AddWord(words, word, ref hasWord);
                }
                else if (IsSeparator(character))
                {
                    AddWord(words, word, ref hasWord);
                    AddCommand(commands, ref words);
                }
                else
                {
                    word.Append(character);
                    hasWord = true;
                }
            }

            AddWord(words, word, ref hasWord);
            AddCommand(commands, ref words);
            return commands;
        }

        public static int GetLastCommandStart(string input)
        {
            bool isQuoted = false;
            int commandStart = 0;

            for (int index = 0; index < input.Length; index++)
            {
                char character = input[index];
                if (character == Quote)
                {
                    isQuoted = !isQuoted;
                }
                else if (!isQuoted && IsSeparator(character))
                {
                    commandStart = index + 1;
                }
            }

            return commandStart;
        }

        public static bool IsValidCommandName(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return false;
            }

            foreach (char character in name)
            {
                if (character == Quote || char.IsWhiteSpace(character) || IsSeparator(character))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool IsSeparator(char character)
        {
            return character == CommandSeparator || character == PipeSeparator;
        }

        private static void AddWord(List<string> words, StringBuilder word, ref bool hasWord)
        {
            if (!hasWord)
            {
                return;
            }

            words.Add(word.ToString());
            word.Clear();
            hasWord = false;
        }

        private static void AddCommand(List<List<string>> commands, ref List<string> words)
        {
            if (words.Count == 0)
            {
                return;
            }

            commands.Add(words);
            words = new List<string>();
        }
    }
}
