# DotNetCommons.Text

## Purpose and boundaries

Parsing, matching and text-format helpers: Aho-Corasick, wildcards, natural sort, CSV, fixed-width records,
tokenizer, shunting-yard, log/config parsers, Markdown data reading, `TextTools`, and small text-file readers in `Misc/`
(`FortuneCookieReader`). Same rule as core: **BCL only.** General string extension methods stay in core's
`CommonStringExtensions`. This package is for algorithms and formats.

## Decisions

- 2026-12-07: split out of core because it was big and coherent enough to be a package of its own. Namespaces
  (`DotNetCommons.Text.*`) were kept unchanged so callers only needed a package reference.
- 2026-12-07: `FortuneCookieReader` moved here from core's `IO/`. Its namespace changed from `DotNetCommons.IO`
  to `DotNetCommons.Text.Misc`, which is source-breaking for callers.
- `DotNetCommons.Web` references this package for a single `Wildcards.ToRegex` call in `Elements/HElement.cs`.
  Accepted because Text is dependency-free. If that changes, move `Wildcards` to core instead.
- 2026-12-16: The fluent tokenizer configuration gives literals precedence over character runs and matches
  keywords against whole identifiers. The constructor keeps legacy character-run precedence for existing grammars.
- 2026-12-16: `ApacheLogParser` stays public as a small combined access-log parser and an example of fluent
  tokenizer configuration.
- 2026-12-16: `FixedWidthConverter` writes missing nullable numbers as spaces when the built-in numeric field
  uses zero padding. Older all-zero records are interpreted as zero because they used identical bytes for zero
  and null. Direct calls to `FixedNumberAttribute` retain their padding and parse return conventions.
- 2026-12-16: `MarkDownDataReader` moved here from EF because it binds data to CLR properties without EF.
  Markdown defaults live in fenced blocks so each section can hold its description, defaults, and table together.

## Constraints and traps

- A tokenizer can scan concurrently. Legacy character modes and section closers are read from the supplied
  definitions, so callers must keep them stable during scans. Fluent tokenizers capture their rules at build
  time. Any state captured by a caller-supplied predicate is still the caller's responsibility.

## Testing

`test/DotNetCommonTests.Text`.
