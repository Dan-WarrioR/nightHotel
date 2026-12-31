using System;
using System.Collections.Generic;
using UnityEngine.Scripting;

namespace DanWRTools.DevConsole
{
    [RequireDerived]
    public abstract class ConsoleCommandBase
    {
        public abstract string Name { get; }

        public abstract string Description { get; }

        public virtual string Usage => GeneratedUsage;

        public IReadOnlyList<Type> ParameterTypes { get; }

        internal string GeneratedUsage { get; set; }

        internal ConsoleCommandBase(params Type[] parameterTypes)
        {
            ParameterTypes = parameterTypes;
        }

        internal abstract void Invoke(ConsoleArguments arguments);
    }
}
