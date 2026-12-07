# DotNetCommons.Blazor

## Purpose and boundaries

Blazor form inputs (`Forms/AppInput*`, `AppButton`) and components (`AppField`, `AppIcon`, theming). CSS class
handling uses core's `CssClassList` (`DotNetCommons.Html`, imported in `_Imports.razor`).

## Decisions

- 2026-12-07: `DotNetCommons.Base` (which held only `CssClassList`) was deleted. `CssClassList` moved to core rather than here, so it stays
  usable outside Blazor.

## Constraints and traps

- References the `Microsoft.AspNetCore.App` shared framework, so this package **cannot be used from a Blazor
  WebAssembly client project** as things stand. Making it WASM-friendly would mean switching to
  `Microsoft.AspNetCore.Components.Web` package references. Not done yet.

## Testing

No test project. `examples/BlazorDemo` exercises the components.
