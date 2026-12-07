# BlazorDemo (example)

## Purpose and boundaries

Showcase and manual test bed for `DotNetCommons.Blazor` components, styled with Tailwind. Uses `AddCommonConsole()`
logging from `DotNetCommons.Console`.

## Constraints and traps

- The build runs `npm run build:css` (target `BuildTailwindCss` in the csproj), so it needs Node/npm and installed
  `node_modules`. Design-time builds skip it. If the solution build fails here, check npm first.
- The `_ContentIncludedByDefault Remove="Components\Controls\…"` entries in the csproj are leftovers from when the
  components lived in this project. They're harmless.
