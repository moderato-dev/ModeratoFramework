# ADR-0013: Distribution and supply chain

Accepted · framework · 2026-12-08

Amendment decided 2026-12-16: GitHub (moderato-dev, public later) instead of Azure DevOps; scanning and updates per ADR-0037, releases per ADR-0038

## Context
- Moderato is internal and proprietary, hosted in Azure DevOps.
- A private feed with public upstreams is open to dependency confusion: someone publishes `Moderato.Results` on nuget.org.

## Decision
- Repo, pipelines and Claude Code marketplace in Azure DevOps. License: proprietary.
- Packages in Azure Artifacts, with the public-ready prefixes `Moderato.*` (NuGet) and `@moderato/*` (npm).
- Defence in depth:
|Layer|Measure|
|-|-|
|Feed|"Allow externally sourced versions" stays off (default) for `Moderato.*`|
|NuGet client|Package Source Mapping in `nuget.config`: `Moderato.*` → Moderato feed only|
|npm client|`.npmrc`: `@moderato:registry=<feed>`|
|Public registries|Reserve `Moderato` everywhere (see below)|
|CI|Lock files on by default via `Moderato.Sdk`, locked mode in CI; pnpm `--frozen-lockfile`. Opt out: `ModeratoLockFiles=false` + reason + human approval|

## Reservation
1. Check availability: `nuget.org/packages?q=Moderato`, `npmjs.com/org/moderato`. Taken → choose another prefix now.
2. nuget.org: create the `Moderato` organisation; request the `Moderato.*` prefix (mail account@nuget.org with owner and prefix); publish a placeholder `Moderato` package if the criteria require one.
3. npm: create the `moderato` organisation (reserves `@moderato`).
4. Optional: same name for a GitHub organisation and a domain.

## Consequences
- Every project gets `nuget.config` and `.npmrc` from the template.
