using System;

namespace DanWRTools.DevConsole
{
    internal sealed class ConsoleArgumentException : Exception
    {
        public ConsoleArgumentException(string message) : base(message)
        {
        }
    }
}
