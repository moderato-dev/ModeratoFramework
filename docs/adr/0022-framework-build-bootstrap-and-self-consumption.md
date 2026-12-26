# ADR-0022: Build bootstrap, self-consumption and lock files

Accepted · framework · 2026-12-11

Amendment decided 2026-12-16: Banking = snippet source (done)

## Context
- Moderato.Sdk is an MSBuild SDK delivered by NuGet, but the repo that builds it must build before it is packed.
- Consumers keep lock files (ADR-0013); this repo's packages reference each other by project.
- The framework should consume its own conventions: same strict props and analyzers as an app.

## Decision
- The repo builds with its own SDK imported by path: `src/dotnet/Directory.Build.props` / `.targets` import `Tooling/Moderato.Sdk/Sdk/Sdk.props` / `.targets`; `tests/` (including Banking) imports the same files. No `msbuild-sdks` entry in this repo.
- `Moderato.Analyzers` is a project reference (analyzer only) here instead of the package the SDK adds for consumers. Roslyn components target netstandard2.0, are packed under `analyzers/dotnet/cs` and are development dependencies.
- Output goes to `artifacts/` (`UseArtifactsOutput`, `MODERATO_ARTIFACTS_PATH` moves it, e.g. a container volume).
- Lock files are off inside this repo (`ModeratoLockFiles=false`, reason in `src/dotnet/Directory.Build.props`): Moderato.* are project references, third-party versions are exact central pins, and a lock file would list the packages of every referenced project, so one package change would rewrite the lock files of all dependents. Revisit once the package set is stable.
- Consumers get lock files on and locked mode in CI from `Moderato.Sdk`; `tests/PackSmoke` keeps that default and is the proof.
- Gates: `node scripts/pack-smoke.mjs` (pack locally, restore and build a consumer of the packed SDK) for package changes; `node scripts/template-smoke.mjs` (install the templates in an isolated hive, generate app, module and feature, build with 0 warnings, test) for template changes.
- Banking (`tests/Banking`) references packages by project (`$(ModeratoSource)`) with the swap to `Moderato.Layer.*` package references written in each csproj comment; it is the compiled, tested source of the skill snippets (ADR-0014).

## Rejected
|Alternative|Why|
|-|-|
|Build the repo with the packed SDK|Chicken and egg; slow inner loop|
|Lock files in the framework repo now|Parallel package work collides on every dependency change|
|Analyzers as package reference inside the repo|Needs a pack before every build|

## Consequences
- The pack path (SDK, analyzers, packed docs) is only proven by `pack-smoke`; run it for every package change.
- Third-party version bumps change only `Directory.Packages.props`; consumers' lock files change when they upgrade Moderato.
