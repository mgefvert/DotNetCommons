# DotNetCommons.EF

## Purpose and boundaries

Provider-neutral EF Core patterns: CRUD operations, `[Patch]`-based partial updates, data seeding, `DbConcurrentList`,
`DateOnly` conversion, Markdown test-data reading. Provider-specific (MySQL) setup belongs in consumers.

## Decisions

- `EfCore/CrudOperations` is the current CRUD API. `ICrudService`/`CrudService` are `[Obsolete]`, parked in `_Obsolete/`
  (namespace `DotNetCommons.EF._Obsolete` since 2026-12-07, which is source-breaking for callers), with no remaining
  in-repo consumers. Delete them once external projects have migrated.

## Constraints and traps

- `ObjectManagement/Patch` only touches properties marked `[Patch]`, and matches collection members by key.
  `PatchMode` decides whether members can be created or removed. Preserve these semantics, and test the null,
  create and remove cases when changing them.

## Testing

`test/DotNetCommonTests.EF` (patching, `TestDataReader` with Markdown fixtures under `TestData/`). No coverage yet for
`CrudOperations`, seeding, `DbSetExtensions` or `DbConcurrentList`.

## Open questions

- 2026-12-07: the owner considers this package half-realized and intends to rework it. Direction undecided; ask
  before large changes. `TestDataReader` may belong with seeding; the Services job queue might move here.
- 2026-12-07: `EfCore/DbConcurrentList` is untested and wasn't used for the Services event log. Known issues for the
  rework: it handles a single string key only, its cache uses `CurrentCultureIgnoreCase` (culture-dependent, unlike the
  DB collation), and it swallows every exception from the insert, not just duplicate-key errors. Services shows a
  MySQL alternative (`ON DUPLICATE KEY UPDATE id = LAST_INSERT_ID(id)`) in `MySqlEventLogStore`.
