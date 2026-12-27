# Packages

Overview: [claude/plugins/moderato-dotnet/skills/packages/references/overview.md](../claude/plugins/moderato-dotnet/skills/packages/references/overview.md).
Per package docs (also the package README): same folder, `<Package>.md`.

## Layout
|Path|What|
|-|-|
|`Moderato.slnx`|All packages and tests; solution folders follow the package levels (ADR-0042)|
|`src/dotnet/<Group>/<Package>/`|One project per package; the csproj holds only its own references. Groups (ADR-0012): `Layers`, `Modules/<Family>`, `AspNetCore`, `EntityFrameworkCore`, `Core`, `Tooling`; table: `scripts/lib/packages.mjs`|
|`src/dotnet/Modules/<Module>/`|A family: its libraries (`Moderato.Files.*`) and its framework module (`Moderato.Modules.<Module>*`) with the tests of the module beside it (ADR-0012); `Moderato.Modules.*.Tests` get the settings of `tests/` (`Modules/Directory.Build.*`)|
|`src/dotnet/Modules/<Module>/web/`|The module's frontend, once it has one: npm package `@moderato-dev/module-<module>` (ADR-0012)|
|`src/web/packages/`|Shared npm packages that belong to no module|
|`src/dotnet/Modules/<Module>/Moderato.Modules.<Module>/{Domain,Application,Infrastructure,Api}/`|Its layers in one project, only the ones it needs; the root holds the module class and its registration. Direction, provider rule and when to split into projects: ADR-0012; checked by `KeepingModuleLayersApart` (`tests/Moderato.Testing.Architecture.Tests`)|
|`tests/<Package>.Tests/`|xUnit v3 on Microsoft.Testing.Platform (`global.json`)|
|`src/devcontainer/`|Devcontainer base image, published to GHCR (ADR-0017); repos build `FROM` it|
|`tests/PackSmoke/`|Consumer of the packed SDK and packages, outside the repo build settings|
|`Directory.Packages.props`|Approved third-party versions (ADR-0006); `Moderato.*` versions are in `Sdk.props`|

## Build settings
- The repo builds with its own SDK: `src/dotnet/Directory.Build.props` / `.targets` import `Tooling/Moderato.Sdk/Sdk/Sdk.props` / `.targets` by path; `tests/` imports the same files.
- `Moderato.Analyzers` is a project reference (analyzer only) here, instead of the package the SDK adds for consumers.
- Roslyn components (`IsRoslynComponent`): netstandard2.0, packed under `analyzers/dotnet/cs`, development dependency.
- Output in `artifacts/` (or `$MODERATO_ARTIFACTS_PATH`). No lock files in this repo (reason in `src/dotnet/Directory.Build.props`); `tests/PackSmoke` keeps the consumer default.
- Public API (#10): every package with an assembly (not Roslyn components, not meta-packages, SDK or templates) tracks its API in `PublicAPI.Shipped.txt` (released) and `PublicAPI.Unshipped.txt` (since then) with PublicApiAnalyzers; a change missing from the files fails the build (RS0016/RS0017). Update: `dotnet format analyzers src/dotnet/<Package>/<Package>.csproj --diagnostics RS0016 --severity info`, or the IDE code fix. At a release, Unshipped moves to Shipped; package validation (`EnablePackageValidation` + baseline) is added at the first release.
- Registration names (#28): the rule lives in `claude/plugins/moderato-dotnet/skills/dotnet-backend/references/architecture.md` (Wiring); `scripts/tests/registration-names.test.mjs` checks every package's `PublicAPI.*.txt` (also C# 14 extension blocks) and the source for generic `this TBuilder` registrations (the files drop `where`). App code is not checked by it.
- A test project without source files passes with zero tests; once it has a `.cs` file, zero tests fails.

## Comments
- XML docs (`src/dotnet`) and TSDoc (`src/web`) only on the public API: public or protected types and members, exports and their members. At most 5 lines, tags included; the `<param>` of a record is the doc of that member and does not count. More to say → `<Package>.md`.
- Everything else, tests included: no comment, except a required why (constraint, invariant, workaround) of at most 2 lines.
- Gate: `scripts/tests/comments.test.mjs`; whether a why is required is for review. Apps have a stricter rule: `dotnet-backend` platform.md, Comments.

## New package
```bash
node scripts/new-package.mjs Jobs.InMemory --ref Jobs.Abstractions   # --analyzer | --meta, --no-tests
```
Creates the project, public API files, test project and doc in the group folder of its family (a new family first gets a level and a group in `scripts/lib/packages.mjs`; `scripts/tests/module-folders.test.mjs` checks the place, `module-frontends.test.mjs` that of its npm package), adds it to `Moderato.slnx` and `Sdk.props`. A package needs a level first (ADR-0042): the level table lives only in `scripts/lib/packages.mjs`; `scripts/tests/package-levels.test.mjs` fails on a reference to a higher level or a same-level reference the rule forbids, over every csproj and `package.json`. The same test checks that the `<Description>` starts with the project layer the package is for ("For Domain.Shared, contracts: ..."); the skeleton has a placeholder to replace. Then: row in `overview.md`.

Does the package open a door (ADR-0063)? Mark it in its csproj with the line that adds it; a host with the package but without that line warns at start (`Moderato.ServiceDefaults`):
```xml
<ItemGroup>
  <AssemblyMetadata Include="Moderato:OpensDoor" Value="builder.AddModeratoImpersonation()" />
</ItemGroup>
```
The check knows the line was called when a type or factory of the package itself is registered: `Add…()` registers at least one, and no other package registers types of it.
