# DotNetCommonTests.Console project context

MSTest/FluentAssertions coverage for `DotNetCommons.Console`, targeting `net10.0` with coverlet. Moved out of `DotNetCommonTests` on 2026-12-07 together with the source. Covers command discovery, parsing, resolution, scheduling and hooks (`Commands/`), the attribute-based command-line parser and `Spawn` (`Sys/`). Process tests must clean up spawned processes.

Gaps: logging formatter, `ProgressBar`, `ScreenMenu`, `CtrlBreak`, `ClockJobRunner` (see `src/DotNetCommons.Console/TODO.md`).

Run `dotnet test test/DotNetCommonTests.Console/DotNetCommonTests.Console.csproj`.
