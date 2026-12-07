# DotNetCommons.Services

## Purpose and boundaries

A library of low-dependency, easily reusable services: email (SMTP/debug), SMS (Spirius/debug), Ipify, and a
database-backed job queue. **No third-party packages beyond HTTP.** A new integration should be implementable with
`HttpClient` and the BCL.

## Decisions

- 2026-12-07: kept as one package named `Services` (not split or renamed to `Messaging`). Legacy `Old/` models removed.
- The job queue is the only reason this project depends on EF Core. Its long-term home is undecided (see EF's
  open questions).

## Constraints and traps

- Debug integrations log instead of contacting providers. They are the test seam. Tests must never send real email/SMS.
- Email and SMS configuration have allow-lists (domains or numbers) that gate recipients. Keep them enforced in every send path.
- Job queue: every state transition must check worker ownership and that the job isn't closed. Retries use
  exponential backoff. Time comes from the injected `TimeProvider`.

## Testing

`test/DotNetCommonTests.Services`. Queue tests run against SQLite (`Microsoft.EntityFrameworkCore.Sqlite`). Use fake
time for queue timing.
