# DotNetCommons.PlaywrightTesting

## Purpose and boundaries

A custom Playwright test runner (`TestRunner`, attributes for setup/teardown/ordering) plus page helpers
(`PlaywrightPage`, screenshots). **Under review. Read `TODO.md` before changing anything.** Most of it duplicates
`Microsoft.Playwright.MSTest` and Playwright's own auto-retrying assertions.

## Decisions

- 2026-12-07: kept for now because at least one external project depends on the custom runner. Modernisation and
  eventual replacement are planned in `TODO.md`.

## Constraints and traps

- Ownership chain for async disposal: the session owns the browser, the context owns pages, and runner-created test
  instances follow the attribute lifecycle.
- `TestRunner.Run()`'s return value is currently meaningless, and results are collected from parallel tests without
  locking. See `TODO.md` before relying on either.

## Testing

No test project. Verification needs Playwright browser binaries and a controlled local site.
