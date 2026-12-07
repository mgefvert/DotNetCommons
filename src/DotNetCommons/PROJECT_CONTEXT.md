# DotNetCommons project context

## Purpose and boundaries

`DotNetCommons` is the cross-platform core library for genuinely reusable helpers. It targets `net10.0` with nullable reference types and implicit usings enabled. **It references the BCL only: no NuGet packages, no framework references.** Keep it that way; anything needing a package belongs in a sibling module. Closely related siblings: `DotNetCommons.Text` (parsing and text formats) and `DotNetCommons.Console` (CLI, console UI and logging). Every addition must have unit coverage in `test/DotNetCommonTests`.

The public API is broad and mature. Prefer an existing helper over adding a near-duplicate, and preserve current behavior unless tests and consumers are deliberately updated.

## Architecture and major APIs

- **Results and errors:** `Result<T>`, `Results<T>`, `Error`, and `AppException` model success/failure and user-facing HTTP status errors. `LittleStateMachine<T>` implements configured states, parent states, transitions, and arrival/departure hooks.
- **Collections:** `CircularBuffer<T>` is a fixed-capacity FIFO; `Grid<TRow,TCol,TData>` stores sparse two-dimensional data, inverts/manipulates it, and renders CSV, HTML, or Markdown. Random draws (formerly `DrawList<T>`) are `RandomOrder()` in `CommonCollectionExtensions`, with optional multiple passes, no consecutive repeats, and an injectable `Random`.
- **Html:** `CssClassList` maintains normalized CSS class tokens and `CssClassOverrides` merges override sets (namespace `DotNetCommons.Html`). Used by `DotNetCommons.Blazor`; kept here because it is framework-neutral.
- **Check digits and numerics:** Luhn and ABA calculation/append/validation; factor discovery, delimited sequences, ordinals, Roman numerals, an LCG randomizer, and `Federated48Key` composition/splitting.
- **IO and networking:** compression/decompression (Deflate, GZip, Brotli), fortune-cookie file reading, cookie-container serialization, IP allow/deny lists, URI query construction, and vCard parsing/rendering.
- **Security:** claims lookup, CRC32, password generation/hash/verification, sanitization, TOTP, MySQL login-path reading, legacy stream crypto (`CryptV1`), and AES-GCM/key derivation (`CryptV2`). Cryptographic key types are disposable and clear sensitive buffers.
- **Synchronization:** `Accessor<T>` and `AccessCache<TKey,TValue>` provide synchronized replace/get/cache flows.
- **Temporal:** date ranges/approximations, fake time, time-change waiting, date generation/time-zone lookup, and extensible holidays (Swedish, US, Easter, date-, weekday-, and relative-date rules).

## Extension helper inventory

- `CommonCollectionExtensions`: `Deconstruct`, conditional/range add, `Batch`, extract by index/predicate/range/first/last, `ForEach`, dictionary `Increment`, collection intersection, cardinality checks (`IsEmpty`, `IsOne`, `IsAtLeastOne`, `IsMany`), `Join`, one/many relationship linking, `MinMax`, null filtering, random order/repeat/swap, hex encoding, random `Toss`, tree walking, cyclic item lookup, and indexed enumeration.
- `CommonDateOnlyExtensions`: starts/ends of week, month, and year; inclusive range checks; OLE Automation day; day replacement; `DateTime` conversion; ISO-8601 formatting.
- `CommonDateTimeExtensions`: age in several units, starts/ends of time periods, Unix second/millisecond conversions for `DateTime` and `DateTimeOffset`, proximity/range checks, OLE Automation day, day replacement, `DateOnly` conversion, ISO-8601 formatting, and truncation.
- `CommonStringExtensions`: line breaking/chomping/newline conversion, ordinal-insensitive contains/equality, first-line and null/empty helpers, left/mid/right extraction, ellipsis and masking, whitespace normalization, boolean/numeric parsing, repetition, initial-letter casing, and trim/filter. Companion files add general case conversion and delimited sub-item add/get/count/insert/remove/set.
- `CommonFileInfoExtensions`: derive sibling file/directory paths, create/touch, and read/write text or bytes.
- `CommonIPAddressExtensions`: IPv4/IPv6 conversion to/from unsigned 32-, 64-, and 128-bit integers.
- `CommonPropertyInfoExtensions`: default-value detection and reflected property/value conversion and assignment.
- Other focused extensions: detailed exception text; hash-to-string computation; common HTTP GET/POST deserialization; normal random generation; comparable `Between`/`Limit` and parity checks; type ancestry/nullability/numeric checks; URI query replacement; `TimeProvider` helpers; and claims accessors.

## Implementation conventions and constraints

- Most tests use MSTest plus FluentAssertions. Test folders mirror source areas; add or update focused tests with behavior changes.
- Several APIs are intentionally mutable and fluent. Check return types and existing tests before changing them to immutable patterns.
- Date/time code mixes `DateTime`, `DateTimeOffset`, `DateOnly`, and `TimeProvider`; preserve kind/UTC semantics explicitly.
- `CryptV1` is retained for compatibility. Prefer `CryptV2` for new encrypted payloads.
- `MySqlCnfReader` opens login files for read access with read sharing, so read-only secret mounts and concurrent readers are supported.

## Current state and verification

- Initial scan: 2026-08-23.
- 2026-12-07 (`rework` branch): removed `AI/` (vectors, Ollama), `Colors/` and `CommonDrawingExtensions` (removing the `System.Drawing` usage); moved `Text/` to `DotNetCommons.Text`; moved `Commands/`, `Sys/`, `Logging/`, `ProgressBar` and `CommonConsoleExtensions` to `DotNetCommons.Console`; absorbed `CssClassList` from the deleted `DotNetCommons.Base`. All Microsoft.Extensions package references were removed.

## Next steps

- Run `dotnet test DotNetCommons/test/DotNetCommonTests/DotNetCommonTests.csproj` after core changes.
- Keep this inventory updated when public helpers are added, removed, or substantially redefined.
