# DotNetCommons.Text project context

## Purpose and boundaries

Parsing, matching and text-format helpers targeting `net10.0`. Split out of core `DotNetCommons` on 2026-12-07. It references core only. Like core, it must stay **BCL-only** (no NuGet packages). Tests live in `test/DotNetCommonTests.Text`.

Namespaces are unchanged from when the code lived in core (`DotNetCommons.Text`, `.Text.Csv`, `.Text.FixedWidth`, `.Text.Parsers`, `.Text.ShuntingYard`, `.Text.Tokenizer`), so moving the code didn't break callers at the source level.

## Main components

- **Matching:** `AhoCorasick` multi-pattern search; `Wildcards` file-style wildcard → regex; `NaturalSortComparer`.
- **Formats:** `Csv` (attribute-mapped CSV conversion), `FixedWidth` (attribute-driven fixed-width record reading/writing for strings, numbers, money, dates, times, booleans, chars).
- **Parsers:** `ApacheLogParser`, `ConfigStringParser`.
- **Expressions:** `ShuntingYard` evaluator with function definitions; `Tokenizer` (configurable `StringTokenizer`, `Token`, `TokenList`).
- **`TextTools`:** encoding/UTF-8 checks, ASCII folding, Levenshtein distance, wrapping/splitting helpers.

## Consumers

`DotNetCommons.Console` (command registry and parser) and `DotNetCommons.Web` (`HElement` uses `Wildcards`).

## Verification

Run `dotnet test test/DotNetCommonTests.Text/DotNetCommonTests.Text.csproj`.
