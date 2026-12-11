# DotNetCommons.PlaywrightTesting: TODO

Kept for now because at least one external project depends on the custom runner. On the `rework` branch
(2026-12-07) the only change was to reference `DotNetCommons.Console` instead of core (for `SetConsoleColor`).

## Background

Much of this package duplicates things Playwright and the standard test frameworks now provide:

- **`TestRunner` + `Attributes`** is a custom test framework (discovery, class/test setup and teardown,
  `First`/`Single`/`Parallel`/`Last` ordering, result collection). `Microsoft.Playwright.MSTest` (or `.NUnit`/`.Xunit`)
  provides `PageTest`/`ContextTest` base classes with browser lifetime, parallelism, IDE test explorer integration,
  TRX output and CI support.
- **`PlaywrightPage.Verify*`/`Await*`** poll conditions every 100 ms using selector-string APIs
  (`Page.IsVisibleAsync(selector)` etc.), which Playwright now discourages in favour of locators. Playwright's
  web-first assertions (`await Expect(Page.Locator(sel)).ToBeVisibleAsync()`) already auto-retry, with configurable
  timeouts and much better failure messages (including traces).

The parts that add real value are `ScreenShotHelper` (filename normalisation, serialised screenshot capture),
`ScreenShotAfter`, and the session/context wiring (root URI, per-page naming).

## Recommendations

### Quick fixes (no API change)

1. **Remove the unused `FluentAssertions` reference.** Nothing in the source uses it, and since v8 it has a
   commercial licence, so it shouldn't be pushed transitively onto consumers.
2. **Replace `AsyncEnumerator` (Dasync)** with `Parallel.ForEachAsync` (`TestRunner.cs`, one call site, max degree 3).
   The package is old and unmaintained.
3. **`TestRunner.Run()` returns `!Results.Any()`.** That's `false` whenever any test ran, regardless of outcome.
   It should almost certainly be `Results.All(r => r.Success)`. Confirm against the consuming project before
   changing.
4. **`Results` is a plain `List<TestResult>` written from parallel tests** (`Results.Add` in `RunIndividualTest`,
   called via `ParallelForEachAsync`). That's a data race that can lose results or throw. Use a lock or a
   `ConcurrentBag`/`ConcurrentQueue`.
5. **Exceptions thrown from Playwright event handlers** (`RequestFinished`, `RequestFailed`, `PageError` in the
   `PlaywrightPage` constructor) are raised on Playwright's dispatcher, not on the test's call stack. They won't
   fail the test that caused them, and may crash the process or be swallowed. Collect them in a list and check it
   in `Verify`/teardown instead.
6. `Verify` uses `DateTime.UtcNow` and `Console.WriteLine` directly. Use `TimeProvider` and an `ILogger` or `TextWriter`
   so it can be tested and redirected.

### Modernise (API change)

7. Switch `PlaywrightPage` helpers from selector strings to `ILocator`, and implement `Verify*` on top of
   `Expect(locator)` assertions instead of hand-rolled polling. Keep the selector-string overloads as thin
   wrappers for compatibility.

### Longer term

8. Migrate the dependent project to `Microsoft.Playwright.MSTest` and plain `[TestClass]`/`[TestMethod]` tests, using
   `[DoNotParallelize]`/`[Priority]`/class init for ordering. Then either:
   - **delete this package**, or
   - shrink it to a small **helpers** package on top of `PageTest`: screenshot helper, root-URI navigation, request
     failure capture. No runner, no attributes.
9. There is no test project. If any of this survives step 8, add at least non-browser coverage for discovery and
   lifecycle ordering.
