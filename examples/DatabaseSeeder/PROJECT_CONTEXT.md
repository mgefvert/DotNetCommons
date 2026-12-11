# DatabaseSeeder (example)

## Purpose and boundaries

Executable documentation for `DotNetCommons.EF.DataSeeding`: a `DbContext` implementing reference and test seeders,
with enum-backed reference rows (`AirportType`) and sample data (`Airport`). Keep it minimal and representative of
recommended usage.

## Constraints and traps

- Its `Airport` entities are sample data for the example only. They're unrelated to the airport data removed from
  `DotNetCommons.SqlData`, so don't remove them on that account.
- Running it calls `EnsureCreated` and writes to the database in `ConnectionStrings:Default`. Use a disposable
  database, and keep credentials out of source.
