# DotNetCommons.Console

## Purpose and boundaries

Everything for command-line apps. Each folder is its own namespace:
- `Commands/` (`DotNetCommons.Commands`): attributed command actions plus the command-line parser (`CommandLine*`)
- `Logging/` (`DotNetCommons.Logging`): the compact console log formatter
- `IO/` (`DotNetCommons.IO`): console UI (`ScreenMenu`, `SetConsoleColor`, `ProgressBar`)
- `Sys/` (`DotNetCommons.Sys`): `CtrlBreak`, `Spawn`
- `ClockJobs/` (`DotNetCommons.ClockJobs`): periodic DI-scoped jobs
- `_Extensions/` (root `DotNetCommons`): `ConsoleExtensions`

This is the only package in the core set that pulls in `Microsoft.Extensions.Logging.Console`.

**Read `TODO.md` before making structural changes.** There is a planned cleanup covering namespaces, logging, and
what belongs here.

## Decisions

- 2026-12-07: split out of core so core could be BCL-only.
- 2026-12-07: reorganised by the owner, with namespaces updated to match folders. **Source-breaking:** the parser
  moved from `DotNetCommons.Sys` to `DotNetCommons.Commands`, `ScreenMenu`/`SetConsoleColor` to `DotNetCommons.IO`,
  and clock jobs to `DotNetCommons.ClockJobs`.
- Logging stays in this package (owner's decision). It's used widely and plays well alongside other providers.
- `RootNamespace` is `DotNetCommons`, and no `DotNetCommons.Console` namespace may exist (see AGENTS.md).

## Constraints and traps

- `Commands/CommandLine*` is not legacy. It's the engine behind `DotNetCommonsCommandLineParser`, which
  `CommandActionRegistry` uses by default (swappable via `ICommandLineParser`).
- `Sys/Spawn` owns process lifetime and redirected streams. Use its async/cancellation paths for long-running processes.
- `CtrlBreak` is process-global static state.

## Testing

`test/DotNetCommonTests.Console`. Test namespaces are `DotNetCommonTests.Console.*`, which shadows `System.Console`
inside the test project, so **write `System.Console` explicitly in tests**. Spawn tests start real processes and must
clean them up. Not covered: the logging formatter, `ProgressBar`, `ScreenMenu`, `CtrlBreak`, `ClockJobRunner`.

## Open questions

See `TODO.md`: whether `Spawn` and `ClockJobRunner` belong here, what to do with `Sys`, and logging cleanup.
