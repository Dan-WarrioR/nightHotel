using System;
using UnityEngine.Scripting;

namespace DanWRTools.DevConsole
{
    [RequireDerived]
    public abstract class ConsoleParameterParser
    {
        internal ConsoleParameterParser()
        {
        }

        public abstract Type ParameterType { get; }

        public virtual string TypeName => ParameterType.Name;
    }

    public abstract class ConsoleParameterParser<T> : ConsoleParameterParser
    {
        public sealed override Type ParameterType => typeof(T);

        public abstract bool TryParse(string text, out T value);
    }
}
