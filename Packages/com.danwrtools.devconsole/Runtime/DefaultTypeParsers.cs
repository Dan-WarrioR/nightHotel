using System;
using System.Globalization;

namespace DanWRTools.DevConsole
{
    internal sealed class StringParser : ConsoleParameterParser<string>
    {
        public override string TypeName => "string";

        public override bool TryParse(string text, out string value)
        {
            value = text;
            return true;
        }
    }

    internal sealed class BoolParser : ConsoleParameterParser<bool>
    {
        private const string TrueNumber = "1";
        private const string FalseNumber = "0";

        public override string TypeName => "bool";

        public override bool TryParse(string text, out bool value)
        {
            if (text == TrueNumber)
            {
                value = true;
                return true;
            }

            if (text == FalseNumber)
            {
                value = false;
                return true;
            }

            return bool.TryParse(text, out value);
        }
    }

    internal sealed class IntParser : ConsoleParameterParser<int>
    {
        public override string TypeName => "int";

        public override bool TryParse(string text, out int value)
        {
            return int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
    }

    internal sealed class LongParser : ConsoleParameterParser<long>
    {
        public override string TypeName => "long";

        public override bool TryParse(string text, out long value)
        {
            return long.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
        }
    }

    internal sealed class FloatParser : ConsoleParameterParser<float>
    {
        public override string TypeName => "float";

        public override bool TryParse(string text, out float value)
        {
            return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }

    internal sealed class DoubleParser : ConsoleParameterParser<double>
    {
        public override string TypeName => "double";

        public override bool TryParse(string text, out double value)
        {
            return double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value);
        }
    }

    internal sealed class EnumParser<TEnum> : ConsoleParameterParser<TEnum> where TEnum : struct, Enum
    {
        private const int MaxListedValues = 6;
        private const string ValueSeparator = "|";

        private static readonly bool IsFlags = typeof(TEnum).IsDefined(typeof(FlagsAttribute), false);
        private static readonly string EnumTypeName = BuildTypeName();

        public override string TypeName => EnumTypeName;

        public override bool TryParse(string text, out TEnum value)
        {
            return Enum.TryParse(text, true, out value) && (IsFlags || Enum.IsDefined(typeof(TEnum), value));
        }

        private static string BuildTypeName()
        {
            string[] names = Enum.GetNames(typeof(TEnum));
            return names.Length is > 0 and <= MaxListedValues ? string.Join(ValueSeparator, names) : typeof(TEnum).Name;
        }
    }
}
