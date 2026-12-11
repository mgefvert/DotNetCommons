# AGENTS.md

Instructions for AI coding agents (Codex, Claude Code, …) working in this repository. `CLAUDE.md` imports this file.

## What this is

DotNetCommons: a set of .NET 10 utility libraries intended to be published as separate NuGet packages. The owner
uses them across many personal and work projects, so **public API changes ripple outward**. Prefer additive changes,
and call out anything source-breaking.

## Package map and dependency rules

These rules are hard. Don't add a dependency that breaks them without asking.

| Project (`src/`) | May depend on |
|---|---|
| `DotNetCommons` (core) | **BCL only.** No NuGet packages, no framework references. |
| `DotNetCommons.Text` | Core. BCL only otherwise. |
| `DotNetCommons.Console` | Core, Text, `Microsoft.Extensions.{DependencyInjection.Abstractions, Logging.Abstractions, Logging.Console}`. |
| `DotNetCommons.Services` | Core. No third-party packages beyond HTTP. (EF Core currently, for the job queue; see its context file.) |
| `DotNetCommons.EF` | Core, EF Core. |
| `DotNetCommons.Web` | Core, Text, ASP.NET Core shared framework. |
| `DotNetCommons.Blazor` | Core, ASP.NET Core shared framework. |
| `DotNetCommons.SqlData` | Core, EF, EF Core Relational, Dapper. |
| `DotNetCommons.WinForms` | Windows-only. Legacy; maintain, don't expand. |
| `DotNetCommons.PlaywrightTesting` | Console, Playwright. Under review. |

`commons/` is a maintenance CLI and `examples/` are executable documentation. Neither is published.

## Build and test

```
dotnet build DotNetCommons.slnx
dotnet test DotNetCommons.slnx
```

- All tests should pass and the build should be warning-free. Run the full solution after cross-project changes.
- Tests: MSTest + FluentAssertions, one test project per library (`test/DotNetCommonTests[.X]`). Folders mirror
  the source project. New behaviour needs tests.
- `InternalsVisibleTo` is declared in each project's csproj (`<InternalsVisibleTo Include="DotNetCommonTests.X" />`).
  Don't add `AssemblyInfo.cs` files.
- A test project whose namespace ends in `.Console` (`DotNetCommonTests.Console`) shadows `System.Console` inside that
  project. Write `System.Console` explicitly there.
- `examples/BlazorDemo` runs `npm run build:css` (Tailwind) as a build step, so it needs Node/npm and `node_modules`.

## Code conventions

- `net10.0`, nullable enabled, implicit usings, file-scoped namespaces.
- **Namespace follows folder** within a project (`src/DotNetCommons.EF/EfCore/` → `DotNetCommons.EF.EfCore`).
  Exception: `_Extensions/` folders don't add a segment. Extension classes live in the project's root namespace
  (for discoverability), configured as Rider `NamespaceFoldersToSkip` in each project's `.csproj.DotSettings`. Add that
  setting when creating a project with an `_Extensions/` folder.
- When code moves between projects, prefer keeping its namespace so callers only change package references. If you
  do change a namespace, call it out as source-breaking.
- **Never create a `DotNetCommons.Console` namespace.** Inside any `DotNetCommons.*` namespace it would shadow
  `System.Console` and break every `Console.WriteLine`. This is why the Console project's `RootNamespace` is `DotNetCommons`.
- `DateTime` properties with a `Z` suffix (`CreatedZ`, `LastSeenZ`) hold UTC. Inject `TimeProvider` for time-dependent
  code; core has `FakeTimeProvider` for tests.
- Database schema is managed with `mydeploy` (see `src/DotNetCommons.SqlData`) or `EnsureCreated` in examples. No
  project uses EF migrations; don't add them.

## Safety

- `commons` and `examples/DatabaseSeeder` modify real MySQL databases, and `commons` downloads external datasets.
  Don't run them as a "test" without asking.
- Never let tests or examples send real email/SMS. Use the debug integrations in Services.
- Don't commit secrets (`appsettings*.json` connection strings, mysql login paths).

## Environment notes (owner's machine)

Windows, with PowerShell and Git Bash both available. In Git Bash, `perl -i` silently does nothing (Windows perl
needs a backup suffix). Use `sed -i` or an editor tool for in-place edits. MySQL access goes through
`mysql_config_editor` login paths (e.g. `root.local`).

## Per-project context files

Every project may have a `PROJECT_CONTEXT.md`, and some have a `TODO.md`. **Before changing a project, read its
`PROJECT_CONTEXT.md` (and `TODO.md` if present).** Test projects don't have their own; their notes live in the
source project's file under "Testing".

### What belongs in a PROJECT_CONTEXT.md

Only what an agent can't quickly derive from the code:

- **Purpose and boundaries.** What belongs here, and what explicitly doesn't, with pointers to where it goes instead.
- **Decisions and their reasons.** "X was removed / kept / placed here because Y" (dated, `YYYY-MM-DD`). This is the
  most valuable section: it stops agents from undoing deliberate choices.
- **Constraints and traps.** Invariants, non-obvious behaviour, things that look wrong but are intentional, and
  things that look fine but bite.
- **Testing.** Where the tests live, anything special needed to run them, and notable coverage gaps.
- **Open questions.** Undecided direction, with a pointer to `TODO.md` for actionable work.

### What does not belong

- API inventories, class or method lists, folder listings. Grep is faster and never stale.
- Restating the csproj (target framework, package list) beyond the dependency *rules* above.
- Session logs and status notes ("initial scan", "no work in progress", "build blocked because…").
- Step-by-step change history. That's what git is for; keep only the *decision* and its reason.
- Anything a competent .NET developer would assume by default.

### Format and size

Use these headings, omitting empty ones: `Purpose and boundaries`, `Decisions`, `Constraints and traps`, `Testing`,
`Open questions`. Aim for under ~40 lines. If a file grows past that, it's probably collecting inventory. Write
plain, specific statements, and name files and types so they can be grepped.

### Keeping them current

- When you change a project's boundaries, dependencies or conventions, or make or reverse a decision, update its
  `PROJECT_CONTEXT.md` **in the same change**.
- If you find a statement that is wrong, fix or delete it. Don't work around it. A stale context file is worse than none.
- When a `TODO.md` item is done, delete it (and record any resulting decision in `PROJECT_CONTEXT.md`). Delete the
  file when it's empty.
- Repo-wide rules go here in `AGENTS.md`, not in individual project files.
