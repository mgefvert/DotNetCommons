# commons (CLI)

## Purpose and boundaries

The owner's internal maintenance CLI: imports geo and IP reference data into the `DotNetCommons.SqlData` database
(`import geo all|areacodes|countries|zip`, `import ip`; `lookup ip` and `test ip` query it), plus `gen pw` and `dev clean`. Routes are space-separated words. A consumer of the libraries, not
a library. It may use third-party packages (BCrypt, CsvHelper, MySQL EF provider) that the libraries can't.

## Decisions

- 2026-12-07: `import geo airports` removed along with the airport data.

## Constraints and traps

- **Imports download external datasets and overwrite tables in the target MySQL database.** Never run an import to
  "test" something. Ask first, and double-check the `-c|--connection` login path.
- MySQL credentials come from `mysql_config_editor` login paths, read via core's `MySqlCnfReader`. Keep
  credentials out of `appsettings.json`.

## Testing

No automated tests. Safe smoke test: build, then run with no arguments, which prints the command list. `test ip` calls an external IP service but writes nothing.
