namespace DanWRTools.DevConsole
{
    public interface IConsoleCommand
    {
        string Name { get; }

        string Description { get; }

        string Usage { get; }

        void Execute(string[] arguments);
    }
}
