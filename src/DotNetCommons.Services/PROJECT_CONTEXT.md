# DotNetCommons.Services

## Purpose and boundaries

A library of low-dependency, easily reusable services: email (SMTP/debug), SMS (Spirius/debug), Ipify, a
database-backed job queue, and the business event log (`EventLog/`). **No third-party packages beyond HTTP.** A new
integration should be implementable with `HttpClient` and the BCL. The job queue and event log share the
`commonservices` database (`Schema/`).

## Decisions

- 2026-12-07: kept as one package named `Services` (not split or renamed to `Messaging`, nor renamed to match the
  `commonservices` database). Legacy `Old/` models removed. The owner may revisit the naming.
- The job queue is the only reason this project depends on EF Core. The event log deliberately doesn't use EF:
  `MySqlEventLogStore` is plain ADO.NET over a `Func<DbConnection>`, so no MySQL package is needed here.
- 2026-12-07: the event log records **business events only** (daily error mails, statistics per action, user or
  system), not diagnostics or telemetry. `logs` is a small star schema: `logs_systems` (app, environment, host),
  `logs_actions` (name plus HTTP verb, `''` when none), `logs_users` (email). Multi-tenancy is out of scope for now.
- `EventLogWriter`: one background loop per process collects for `FlushInterval` (1 s), resolves dimension IDs
  through its own caches, and writes one multi-row INSERT per batch. Being the only reader, it needs no locks, so
  `DbConcurrentList` isn't used. Races between processes are settled by the unique keys, using
  `INSERT … ON DUPLICATE KEY UPDATE id = LAST_INSERT_ID(id)`.
- Durability is best effort: disposal (container shutdown, `await using`) drains within `ShutdownTimeout`, with
  `ProcessExit` and unhandled exceptions as fallbacks. A hard kill loses the buffer. `LogAsync` writes through for
  events that must survive. A local spool file was rejected (several processes per host, IIS recycles, replay order).

## Constraints and traps

- **Schema workflow:** the `.sql` files in `Schema/tables` are the source of truth. Edit them, then from this project
  directory run `mydeploy schema deploy -c <login-path> -d commonservices -p Schema` (`--dry-run` first).
  `mydeploy schema generate … -g` pulls changes made on the server.
- `logs_actions.httpMethod` must stay `NOT NULL`: MySQL unique keys accept any number of rows with NULL in them,
  which would defeat the get-or-create race protection.
- Actions must be route templates or method/job names, never raw URLs with IDs (each value becomes a row).
- `EventLogWriter` channel uses `BoundedChannelFullMode.Wait` + `TryWrite`. `DropWrite` silently returns true.
  The drop report is carried into the next batch, not queued, since the channel is full when drops happen.
- After a failed insert, `PingAsync` decides: database down means retry with back-off, while database up means bisect
  the batch and drop only the rejected row.
- Debug integrations log instead of contacting providers. They are the test seam. Tests must never send real email/SMS.
- Email and SMS configuration have allow-lists (domains or numbers) that gate recipients. Keep them enforced in every send path.
- Job queue: every state transition must check worker ownership and that the job isn't closed. Retries use
  exponential backoff. Time comes from the injected `TimeProvider`. `ClaimJob` claims by ID and returns only that job.
  Closed jobs keep their `workerId`, so never select "this worker's jobs" without filtering on state.

## Testing

`test/DotNetCommonTests.Services`. Queue tests run against SQLite (`Microsoft.EntityFrameworkCore.Sqlite`). Event log
writer tests use `FakeEventLogStore`. `MySqlEventLogStoreTests` (category `MySql`) create and drop a throwaway
`commonservices_test_*` database using login path `DOTNETCOMMONS_TEST_MYSQL` (default `root.local`), and are
inconclusive without one.
