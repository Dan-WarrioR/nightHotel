# DanWR Tools - Dev Console

UI Toolkit developer console. Shows the Unity log, runs commands with typed arguments, chains commands, autocompletes command names with Tab. Exists only in the Editor and Development Builds; in release builds the console object destroys itself.

## Adding a command

Derive from `ConsoleCommand` (no arguments) or `ConsoleCommand<T1>` ... `ConsoleCommand<T1, T2, T3, T4, T5>`. `Execute` receives the arguments already parsed.

```csharp
public sealed class TimeScaleCommand : ConsoleCommand<float>
{
    public override string Name => "timescale";

    public override string Description => "Sets Time.timeScale.";

    protected override void Execute(float scale)
    {
        Time.timeScale = scale;
        Debug.Log($"Time scale set to {Time.timeScale}");
    }
}
```

- Every command class in an assembly that references `DanWRTools.DevConsole` is found by reflection and created once. It must have only a public parameterless constructor; a command with any other constructor logs an error and is skipped. Dependencies go into an injection method on the created instance (for VContainer: an `[Inject]` method, with the game calling `resolver.Inject(command)` for every entry of `DevConsoleView.Console.Commands`).
- Names are case-insensitive and must be unique, without spaces, quotes, `;` or `|`.
- The usage hint is built from the parsers' type names (`timescale <float>`). Override `Usage` for custom text, for example `pvp <attacker> <defender> <hp> <armor>`.
- Print results with `Debug.Log` / `LogWarning` / `LogError`; the console shows the Unity log.
- A wrong argument count or an argument that does not parse prints a warning with the usage. An exception thrown by `Execute` prints an error.

`help` is a built-in command that lists every registered command.

## Input

- Words are separated by spaces. `"quoted text"` is one word, so `say "hello world"` passes one string.
- `;` or `|` ends a command and starts the next one: `timescale 0.5; god true | spawn Guard 3`. Commands run in order; a failing one does not stop the rest. Separators inside quotes are part of the word.

## Parameter types

Built in: `string`, `bool` (`true`/`false`/`1`/`0`), `int`, `long`, `float`, `double` (numbers use the invariant culture, `0.5`), and every enum (case-insensitive names; the hint lists the values for small enums).

Add a type by deriving from `ConsoleParameterParser<T>` in an assembly that references `DanWRTools.DevConsole`. Parsers are found by reflection and need a public parameterless constructor. A game parser for a type that has a built-in parser replaces it; two game parsers for one type log an error.

```csharp
public sealed class Vector3Parser : ConsoleParameterParser<Vector3>
{
    private const char Separator = ',';
    private const int ComponentCount = 3;

    public override string TypeName => "x,y,z";

    public override bool TryParse(string text, out Vector3 value)
    {
        value = default;
        string[] components = text.Split(Separator);
        if (components.Length != ComponentCount)
        {
            return false;
        }

        for (int index = 0; index < ComponentCount; index++)
        {
            if (!float.TryParse(components[index], NumberStyles.Float, CultureInfo.InvariantCulture, out float component))
            {
                return false;
            }

            value[index] = component;
        }

        return true;
    }
}
```

A command whose parameter type has no parser is not registered and logs an error.

## Scene setup

1. GameObject with a `UIDocument` (Source Asset: `Runtime/UI/DevConsole.uxml`, a PanelSettings with a theme) and `DevConsoleView`. Set the header text with the view's `Title` field.
2. Call `DevConsoleView.Toggle()` from your own input. Use the `Opened` / `Closed` events to switch your game input (for example disable player controls while it is open).

Inside the console: Enter runs the input, Tab completes the first hint of the command being typed, Escape closes.

## Styling

Panel colors are USS variables at the top of `Runtime/UI/DevConsole.uss` (`--dev-console-accent`, `--dev-console-background`, ...).

## IL2CPP

Commands and parsers are created only through reflection. `ConsoleCommandBase` and `ConsoleParameterParser` carry `[RequireDerived]`, so managed code stripping keeps every class derived from them.

## Font

Cascadia Mono, SIL Open Font License 1.1 (`Runtime/UI/Fonts/OFL.txt`).
