# DotNetCommons.WinForms

## Purpose and boundaries

Windows-only legacy helpers: WinForms controls/extensions, Win32 P/Invoke (`WinApi*`), bitmap utilities (`Graphics/`,
unsafe code), and Windows service control. **Maintain, don't expand** (owner's decision, 2026-12-07). New
cross-platform functionality goes elsewhere.

## Constraints and traps

- `NaturalStringComparer` wraps Windows' `StrCmpLogicalW` (Explorer-style sorting). That's intentionally different
  from `DotNetCommons.Text.NaturalSortComparer`. Don't merge them.
- Bitmap lock/unlock, GDI handles, service handles and app-bar registration must stay balanced via `Dispose`/unregister paths.

## Testing

`test/DotNetCommonTests.WinForms` (Windows only): `BitmapBuffer`, bitmap processing, `ExifImage` using the embedded
`Graphics/test.jpg`. Dispose images and buffers even on failure. Service control, P/Invoke, app bar, hotkeys and
elevation are untested.
