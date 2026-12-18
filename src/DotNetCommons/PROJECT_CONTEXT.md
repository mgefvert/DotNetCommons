# DotNetCommons (core)

## Purpose and boundaries

Framework-neutral helpers that any .NET project can reference without pulling in packages. **BCL only.** If something
needs a NuGet package or framework reference, it belongs in a sibling project:
- parsing and text formats → `DotNetCommons.Text`
- CLI, console UI, logging → `DotNetCommons.Console`
- EF → `DotNetCommons.EF`
- ASP.NET Core → `DotNetCommons.Web`

The API is broad and widely consumed. Before adding a helper, grep for an existing one (especially in
`_Extensions/Common*Extensions.cs`) rather than adding a near-duplicate.

## Decisions

- 2026-12-07: `AI/` (vectors, Ollama client) removed. It was experimental and unused.
- 2026-12-07: `Colors/` and `CommonDrawingExtensions` removed. They were rarely used, mature libraries exist
  (Unicolour, Colourful), and they were the only `System.Drawing` dependency.
- 2026-12-07: `CssClassList`/`CssClassOverrides` live here (`Html/`, namespace `DotNetCommons.Html`), not in Blazor or
  Web. They're framework-neutral, and Web's ASP.NET Core reference would make them unusable from other contexts.
- 2026-12-07: `Net/VCard` and `Net/CookieContainerIO` removed. `IO/FortuneCookieReader` moved to
  `DotNetCommons.Text` (`DotNetCommons.Text.Misc`).
- `DrawList<T>` was replaced by `CommonCollectionExtensions.RandomOrder()`.
- 2026-12-18: `CircularBuffer<T>` keeps throwing on overflow by default for compatibility. Overwriting the oldest item is opt-in.

## Constraints and traps

- Several APIs are intentionally mutable and fluent. Check return types and tests before "fixing" them to be immutable.
- Date/time code mixes `DateTime`, `DateTimeOffset`, `DateOnly` and `TimeProvider`. Preserve `DateTimeKind`/UTC
  semantics explicitly.
- `Security/CryptV1` is `[Obsolete]` but kept so existing encrypted payloads can be decrypted. Use `CryptV2` for new data.
- `Numerics/Federated48Key` is a stable, production-critical encoding. Never change its bit layout.
- `Security/MySqlCnfReader` opens files with read sharing on purpose, so that read-only secret mounts and concurrent readers work.
- Crypto key types clear their buffers on `Dispose`. Keep that when touching them.

## Testing

`test/DotNetCommonTests`. Keep tests deterministic: use `FakeTimeProvider` for time, and never embed real secrets in
crypto tests. Thin coverage: parts of `AccessCache`, `Net/UdpBroadcaster`.

## Open questions

- `Security/MySqlCnfReader` is very MySQL-specific for core; it might belong nearer the EF/MySQL code.
- `Net/UdpBroadcaster` is a one-off helper, and a candidate for removal if unused.
