# ADR-0007: Monorepo, one version, Moderato.Sdk

Accepted · framework · 2026-12-07

## Context
- Skills, packages, templates and analyzers must match; base files must update centrally.

## Decision
- One repo `moderato`: `claude/`, `src/dotnet`, `src/web`, `templates/`, `tests/Banking`, `docs/`. The JavaScript workspace root is the repo root (`pnpm-workspace.yaml`, `turbo.json`, `package.json`; packages under `src/web`, a framework module's frontend in its module folder: ADR-0012). One version (`version.json`) for everything; plugin tags `<plugin>--v<version>`.
- `Moderato.Sdk`: MSBuild SDK via NuGet, pinned in `global.json`. Ships strict props, analyzers, `.globalconfig`, and `PackageVersion` of all `Moderato.*`.
- Project keeps only a small `.editorconfig`.
- A check verifies SDK, `@moderato-dev/*` and plugin versions match.
- Names: `Moderato.*`, `@moderato-dev/*`, `moderato-*`.

## Rejected
|Alternative|Why|
|-|-|
|Repo per part|Versions drift|
|Independent versions|Compatibility matrix|
|Copied base files|No central updates|

## Consequences
- Any change = new framework version; projects upgrade as a whole (major = human).
