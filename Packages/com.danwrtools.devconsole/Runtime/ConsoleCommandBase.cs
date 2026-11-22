using System;
using System.Collections.Generic;
using UnityEngine.Scripting;

namespace DanWRTools.DevConsole
{
    [RequireDerived]
    public abstract class ConsoleCommandBase
    {
        internal ConsoleCommandBase(params Type[] parameterTypes)
        {
            ParameterTypes = parameterTypes;
        }

        public abstract string Name { get; }

        public abstract string Description { get; }

        public virtual string Usage => GeneratedUsage;

        public IReadOnlyList<Type> ParameterTypes { get; }

        internal string GeneratedUsage { get; set; }

        internal abstract void Invoke(ConsoleArguments arguments);
    }
}
