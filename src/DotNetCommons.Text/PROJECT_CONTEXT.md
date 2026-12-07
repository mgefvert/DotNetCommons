# DotNetCommons.Text

## Purpose and boundaries

Parsing, matching and text-format helpers: Aho-Corasick, wildcards, natural sort, CSV, fixed-width records,
tokenizer, shunting-yard, log/config parsers, `TextTools`, and small text-file readers in `Misc/`
(`FortuneCookieReader`). Same rule as core: **BCL only.** General string extension methods stay in core's
`CommonStringExtensions`. This package is for algorithms and formats.

## Decisions

- 2026-12-07: split out of core because it was big and coherent enough to be a package of its own. Namespaces
  (`DotNetCommons.Text.*`) were kept unchanged so callers only needed a package reference.
- 2026-12-07: `FortuneCookieReader` moved here from core's `IO/`. Its namespace changed from `DotNetCommons.IO`
  to `DotNetCommons.Text.Misc`, which is source-breaking for callers.
- `DotNetCommons.Web` references this package for a single `Wildcards.ToRegex` call in `Elements/HElement.cs`.
  Accepted because Text is dependency-free. If that changes, move `Wildcards` to core instead.

## Testing

`test/DotNetCommonTests.Text`.
