# DotNetCommons.Console: cleanup TODO

This project was split out of core `DotNetCommons` on the `rework` branch (2026-12-07). The code was moved as-is,
with no behavioural changes. It is a mixed bag and needs a coherence pass. Recommendations below, roughly in
priority order.

## 1. Decide what actually belongs here

The current contents are "everything in core that touched `Console`, `ILogger` or `IServiceProvider`". Not all of it
is console-related:

| Area | Files | Recommendation |
|---|---|---|
| Command actions | `Commands/*` | **Core of this package.** Keep. |
| Command-line parser | `Sys/CommandLine*` | Keep. It's the engine behind `DotNetCommonsCommandLineParser`. Move it next to `Commands/` (see §3). |
| Logging formatter | `Logging/*` | Keep (decided). Clean up per §2. |
| Console UI | `ScreenMenu`, `SetConsoleColor`, `ProgressBar`, `CtrlBreak`, `ConsoleExtensions.HasConsole` | Keep. |
| Process spawning | `Sys/Spawn` | Not console-specific and BCL-only. **Consider moving back to core.** |
| Clock jobs | `Sys/ClockJobRunner*`, `IClockJob` | Not console-specific; it's a hosting/scheduling concern. Consider reworking as an `IHostedService`/`BackgroundService` and moving it to wherever hosting helpers end up (or dropping it in favour of `Microsoft.Extensions.Hosting` + `PeriodicTimer`). |

## 2. Logging (`CommonLogging`, `CommonLoggingFormatter`, `CommonLoggingOptions`)

The formatter is small and plays well with other providers, but:

- **Naming.** `AddCommonConsole()` / `CommonLogging*` say nothing about what it does. Something like
  `AddCompactConsole()` / `CompactConsoleFormatter` would be clearer. Keep the old names as `[Obsolete]` forwarders
  for a release.
- **Colour handling.**
  - Colours are hard-coded ANSI and only disabled when `Console.IsOutputRedirected`. Honour the `NO_COLOR`
    environment variable and expose a `ColorBehavior` option like `SimpleConsoleFormatterOptions` does (consider
    deriving the options from it).
  - `"\x1b[37m"` is commented "dark gray" but is actually light gray/white. Dark gray is `"\x1b[90m"`.
  - The exception text is written inside the colour span. Fine for errors, but it means long stack traces come out
    bold red. Consider resetting before the exception.
- **Timestamps.** Uses `DateTime.Now`/`UtcNow` directly. Inject `TimeProvider` so output can be tested
  deterministically.
- **Newlines.** Uses `"\n"` before the exception and `WriteLine()` at the end, which gives mixed line endings on
  Windows. Pick one.
- **Category trimming.** Only the last segment of the category is shown (`Foo.Bar.Baz` → `Baz`). Ambiguous in larger
  apps. Make it an option (`Full`, `LastSegment`, `None`).
- **Level text.** `Information` renders as four spaces, which is deliberate but surprising. Document it, or make the
  level labels configurable.
- **Tests.** There are none. A formatter is easy to test: feed it a `LogEntry<T>` and a `StringWriter`.

## 3. Namespaces

Code currently lives in five namespaces: `DotNetCommons`, `.Sys`, `.Commands`, `.Logging`, `.IO`. Callers need a
pile of usings to use one package.

- Don't introduce a `DotNetCommons.Console` namespace. It would shadow `System.Console` for every file in a
  `DotNetCommons.*` namespace (`Console.WriteLine` would resolve to the namespace). That's why `RootNamespace` is
  set to `DotNetCommons` in the csproj.
- Suggested target: `DotNetCommons.Commands` (actions, registry, parser: merge `Sys/CommandLine*` into it),
  `DotNetCommons.Logging` and `DotNetCommons.Terminal` (or `.ConsoleUI`) for menus, colours, progress bar and Ctrl-Break.
- `Sys` as a namespace name means nothing. Retire it.
- This is a source-breaking change for consumers (`commons`, `Fleet`, `PlaywrightTesting`, external projects), so
  do it in one go and note it in release notes.

## 4. Smaller issues

- `_Extensions/CommonConsoleExtensions.cs` contains `ConsoleExtensions`, which isn't an extension class. It's one
  static `HasConsole` property. Rename the file, or move `HasConsole` into the console-UI namespace.
- `ClockJobRunner.Dispose()` blocks on `StopAll()` (sync-over-async). Implement `IAsyncDisposable`.
- `ClockJobRunnerItem` uses `DateTime.Now` throughout. Inject `TimeProvider` (core already has `FakeTimeProvider`).
- `ClockJobRunner` polls every 5 seconds with a `Timer`. `PeriodicTimer` plus computing the next due time would be
  simpler and cheaper.
- `Spawn` has a `Thread.Sleep(10)` polling loop (line ~249). Check whether it can await process exit/stream completion instead.
- `CommandActionRegistry` is 766 lines. It handles discovery, routing, parsing, scheduling, hooks and help. Consider
  splitting route resolution and help rendering out.
- `CtrlBreak` is static global state (`ManualResetEvent`, single hook). Fine for CLIs, but it should be documented as such.
- Test coverage: `Commands/` and `Sys/CommandLine*`/`Spawn` are covered. Logging, `ProgressBar`, `ScreenMenu`,
  `CtrlBreak` and `ClockJobRunner` are not.

## 5. Dependencies

`Microsoft.Extensions.Logging.Console` pulls in Configuration, Options and friends. That's accepted here (decided),
but keep this package the *only* place in the core set that does so.
