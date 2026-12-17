# Packages

Overview: [claude/plugins/moderato-dotnet/skills/packages/references/overview.md](../claude/plugins/moderato-dotnet/skills/packages/references/overview.md).
Per package docs (also the package README): same folder, `<Package>.md`.

## Layout
|Path|What|
|-|-|
|`Moderato.slnx`|All packages and tests; solution folders follow the package levels (ADR-0042)|
|`src/dotnet/<Package>/`|One project per package; the csproj holds only its own references|
|`tests/<Package>.Tests/`|xUnit v3 on Microsoft.Testing.Platform (`global.json`)|
|`src/devcontainer/`|Devcontainer base image, published to GHCR (ADR-0017); repos build `FROM` it|
|`tests/PackSmoke/`|Consumer of the packed SDK and packages, outside the repo build settings|
|`Directory.Packages.props`|Approved third-party versions (ADR-0006); `Moderato.*` versions are in `Sdk.props`|

## Build settings
- The repo builds with its own SDK: `src/dotnet/Directory.Build.props` / `.targets` import `Moderato.Sdk/Sdk/Sdk.props` / `.targets` by path; `tests/` imports the same files.
- `Moderato.Analyzers` is a project reference (analyzer only) here, instead of the package the SDK adds for consumers.
- Roslyn components (`IsRoslynComponent`): netstandard2.0, packed under `analyzers/dotnet/cs`, development dependency.
- Output in `artifacts/` (or `$MODERATO_ARTIFACTS_PATH`). No lock files in this repo (reason in `src/dotnet/Directory.Build.props`); `tests/PackSmoke` keeps the consumer default.
- Public API (#10): every package with an assembly (not Roslyn components, not meta-packages, SDK or templates) tracks its API in `PublicAPI.Shipped.txt` (released) and `PublicAPI.Unshipped.txt` (since then) with PublicApiAnalyzers; a change missing from the files fails the build (RS0016/RS0017). Update: `dotnet format analyzers src/dotnet/<Package>/<Package>.csproj --diagnostics RS0016 --severity info`, or the IDE code fix. At a release, Unshipped moves to Shipped; package validation (`EnablePackageValidation` + baseline) is added at the first release.
- Registration names (#28): an extension on `IServiceCollection`, `IHostApplicationBuilder`, `WebApplicationBuilder` or `IHostBuilder` that registers services is `Add*` (`AddModeratoJobs`), like the native `AddDbContext`; `Map*`/`Use*` on the built app or the endpoints stay native; on a Moderato builder `Use*` picks the one implementation (`UseHangfire`), `Add*` adds to a set. `scripts/tests/registration-names.test.mjs` checks every `PublicAPI.*.txt`, and the source for generic `this TBuilder` registrations (the files drop `where`).
- A test project without source files passes with zero tests; once it has a `.cs` file, zero tests fails.

## New package
```bash
node scripts/new-package.mjs Jobs.InMemory --ref Jobs.Abstractions   # --analyzer | --meta, --no-tests
```
Creates the project, public API files, test project and doc, adds it to `Moderato.slnx` and `Sdk.props`. A package needs a level first (ADR-0042): the level table lives only in `scripts/lib/packages.mjs`; `scripts/tests/package-levels.test.mjs` fails on a reference to a higher level or a same-level reference the rule forbids, over every csproj and `package.json`. Then: row in `overview.md`, `node scripts/build-llms-txt.mjs`.
