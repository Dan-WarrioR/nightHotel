# DanWR Tools - Dev Console

UI Toolkit developer console. Shows the Unity log, runs commands, autocompletes command names with Tab. Exists only in the Editor and Development Builds; in release builds the console object destroys itself.

## Adding a command

Create a class anywhere in an assembly that references `DanWRTools.DevConsole` and implement `IConsoleCommand`. It is found by reflection, so it needs a public parameterless constructor.

```csharp
public sealed class TimeScaleCommand : IConsoleCommand
{
    public string Name => "timescale";
    public string Description => "Sets Time.timeScale.";
    public string Usage => "timescale <value>";

    public void Execute(string[] arguments)
    {
        Time.timeScale = float.Parse(arguments[0], CultureInfo.InvariantCulture);
        Debug.Log($"Time scale set to {Time.timeScale}");
    }
}
```

- `arguments` are the words typed after the command name, split on spaces.
- Print results with `Debug.Log` / `LogWarning` / `LogError`; the console shows the Unity log.
- If `Execute` throws, the console prints the error and the command's `Usage`.
- Commands are created once per Play Mode session and reset on entering Play Mode (safe with domain reload disabled).

`help` is a built-in command that lists every command from `DeveloperConsole.Commands`.

## Scene setup

1. GameObject with a `UIDocument` (Source Asset: `Runtime/UI/DevConsole.uxml`, a PanelSettings with a theme) and `DevConsoleView`.
2. Call `DevConsoleView.Toggle()` from your own input. Use the `Opened` / `Closed` events to switch your game input (for example disable player controls while it is open).

Inside the console: Enter runs the command, Tab completes the first hint, Escape closes.

## Font

Cascadia Mono, SIL Open Font License 1.1 (`Runtime/UI/Fonts/OFL.txt`).
