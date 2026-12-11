# Fleet (example)

## Purpose and boundaries

Executable documentation for `DotNetCommons.Console`'s `CommandActionRegistry`: DI-created actions, routing,
inherited option models (`Args/`), lifecycle hooks, scheduling (`broken arrow` composes other actions), and logging
through Serilog. Assembly name `fleet`. Keep it readable and representative of recommended command-action usage, and
update its `README.md` when routes or options change.

## Constraints and traps

- Persists state to `unitStates.json` in the working directory (saved in `finally`).
- Safe to run. List routes (e.g. `list units`) are read-only.
