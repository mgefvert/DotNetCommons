# DotNetCommons.Web

## Purpose and boundaries

ASP.NET Core helpers: a mutable HTML element model with parser (`Elements/`), tag helpers, paginator, menus, view
rendering to string, and middleware (request logging, IP banning, breakpoints). Blazor components go in
`DotNetCommons.Blazor`, not here.

## Decisions

- 2026-12-07: the reference to `DotNetCommons.EF` was removed. It was unused, and only pulled core in transitively.
  Web now references core and Text directly.

## Constraints and traps

- HTML rendering escapes text by default. Raw, style and script content have their own rules, and the tests protect
  those semantics. Don't loosen escaping.
- The element-model mutation methods are fluent by design.
- `Html/HtmlTools` uses `System.Drawing.Color` (lighten/darken, CSS conversion). That's acceptable here (ASP.NET
  Core context), but it must not move to core.

## Testing

`test/DotNetCommonTests.Web` (element model, parser, paginator; Newtonsoft.Json is test-only). Middleware, menus and
`ControllerExtensions` have no tests.
