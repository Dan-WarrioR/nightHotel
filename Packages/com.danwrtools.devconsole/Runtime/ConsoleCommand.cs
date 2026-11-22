namespace DanWRTools.DevConsole
{
    public abstract class ConsoleCommand : ConsoleCommandBase
    {
        protected abstract void Execute();

        internal sealed override void Invoke(ConsoleArguments arguments)
        {
            Execute();
        }
    }

    public abstract class ConsoleCommand<T1> : ConsoleCommandBase
    {
        protected ConsoleCommand() : base(typeof(T1))
        {
        }

        protected abstract void Execute(T1 first);

        internal sealed override void Invoke(ConsoleArguments arguments)
        {
            Execute(arguments.Get<T1>(0));
        }
    }

    public abstract class ConsoleCommand<T1, T2> : ConsoleCommandBase
    {
        protected ConsoleCommand() : base(typeof(T1), typeof(T2))
        {
        }

        protected abstract void Execute(T1 first, T2 second);

        internal sealed override void Invoke(ConsoleArguments arguments)
        {
            Execute(arguments.Get<T1>(0), arguments.Get<T2>(1));
        }
    }

    public abstract class ConsoleCommand<T1, T2, T3> : ConsoleCommandBase
    {
        protected ConsoleCommand() : base(typeof(T1), typeof(T2), typeof(T3))
        {
        }

        protected abstract void Execute(T1 first, T2 second, T3 third);

        internal sealed override void Invoke(ConsoleArguments arguments)
        {
            Execute(arguments.Get<T1>(0), arguments.Get<T2>(1), arguments.Get<T3>(2));
        }
    }

    public abstract class ConsoleCommand<T1, T2, T3, T4> : ConsoleCommandBase
    {
        protected ConsoleCommand() : base(typeof(T1), typeof(T2), typeof(T3), typeof(T4))
        {
        }

        protected abstract void Execute(T1 first, T2 second, T3 third, T4 fourth);

        internal sealed override void Invoke(ConsoleArguments arguments)
        {
            Execute(arguments.Get<T1>(0), arguments.Get<T2>(1), arguments.Get<T3>(2), arguments.Get<T4>(3));
        }
    }

    public abstract class ConsoleCommand<T1, T2, T3, T4, T5> : ConsoleCommandBase
    {
        protected ConsoleCommand() : base(typeof(T1), typeof(T2), typeof(T3), typeof(T4), typeof(T5))
        {
        }

        protected abstract void Execute(T1 first, T2 second, T3 third, T4 fourth, T5 fifth);

        internal sealed override void Invoke(ConsoleArguments arguments)
        {
            Execute(arguments.Get<T1>(0), arguments.Get<T2>(1), arguments.Get<T3>(2), arguments.Get<T4>(3), arguments.Get<T5>(4));
        }
    }
}
