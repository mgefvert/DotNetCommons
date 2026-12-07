# DotNetCommons.Console project context

## Purpose and boundaries

CLI, console UI and logging helpers targeting `net10.0`. Split out of core `DotNetCommons` on 2026-12-07 so that core can stay BCL-only. References core, `DotNetCommons.Text`, and `Microsoft.Extensions.DependencyInjection.Abstractions`, `Logging.Abstractions` and `Logging.Console`. Tests live in `test/DotNetCommonTests.Console`.

**See `TODO.md`.** The code was moved as-is and needs a coherence pass.

## Namespaces

Unchanged from core: `DotNetCommons.Commands`, `DotNetCommons.Sys`, `DotNetCommons.Logging`, `DotNetCommons.IO` (`ProgressBar`) and `DotNetCommons` (`ConsoleExtensions`). `RootNamespace` is `DotNetCommons`. **Never add a `DotNetCommons.Console` namespace:** it would shadow `System.Console` inside every `DotNetCommons.*` namespace.

## Main components

- **Commands:** `CommandAction`, `CommandAction<TArgs>`, `CommandActionAttribute`/`CommandActionAliasAttribute`, and `CommandActionRegistry` provide DI-created, attributed CLI actions. The registry discovers/registers assemblies or commands, resolves routes, parses options, supports default/scheduled commands, and exposes before/after invocation, action and help hooks. `ICommandLineParser` abstracts parsing; `DotNetCommonsCommandLineParser` is the default, built on `Sys/CommandLine*`.
- **Command-line parser (`Sys/CommandLine*`):** attribute-based option parsing and help-text formatting.
- **Logging:** `AddCommonConsole()` registers `CommonLoggingFormatter`, a compact coloured console formatter with `CommonLoggingOptions`.
- **Console UI:** `ScreenMenu<T>`, `SetConsoleColor`, `ProgressBar`, `CtrlBreak`, `ConsoleExtensions.HasConsole`.
- **Process/scheduling:** `Spawn` (process lifetime and redirected streams; use its async/cancellation paths for long-running processes) and `ClockJobRunner` (periodic DI-scoped jobs).

## Verification

Run `dotnet test test/DotNetCommonTests.Console/DotNetCommonTests.Console.csproj`. Commands, the command-line parser and `Spawn` are covered. Logging, `ProgressBar`, `ScreenMenu`, `CtrlBreak` and `ClockJobRunner` are not.
