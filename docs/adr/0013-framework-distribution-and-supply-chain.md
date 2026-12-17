# ADR-0013: Distribution and supply chain

Accepted · framework · 2026-12-08

Amendment decided 2026-12-16: GitHub (moderato-dev, public later) instead of Azure DevOps; scanning and updates per ADR-0037, releases per ADR-0038. Packages in GitHub Packages for now, nuget.org/npmjs (or a custom feed) later; licence stays proprietary until decided (owner, #77)

## Context
- Moderato is internal and proprietary, hosted on GitHub (`moderato-dev`, private for now).
- A private feed with public upstreams is open to dependency confusion: someone publishes `Moderato.Results` on nuget.org.

## Decision
- Repo, workflows and Claude Code marketplace on GitHub. License: proprietary (decided later, #77).
- Packages in GitHub Packages, with the public-ready prefixes `Moderato.*` (NuGet) and `@moderato-dev/*` (npm), published only by `release.yml` (ADR-0038) with `GITHUB_TOKEN` (`packages: write` only in its publish jobs); provenance attestations once the repository is public (private repositories need GitHub Enterprise Cloud).
  - Feeds: NuGet `https://nuget.pkg.github.com/moderato-dev/index.json`, npm `https://npm.pkg.github.com`.
  - Consumers: GitHub Packages needs a token also to read: a classic PAT with `read:packages` in `MODERATO_PACKAGES_TOKEN` (local machine, Azure DevOps secret pipeline variable, GitHub Actions secret). The template's `nuget.config` (`packageSourceCredentials`, `%MODERATO_PACKAGES_TOKEN%`) and `.npmrc` (`_authToken=${MODERATO_PACKAGES_TOKEN}`) read it; nothing secret is committed.
  - GitHub's npm registry accepts only the owner's scope, so the npm packages are `@moderato-dev/*` (#148); `release.yml` publishes them.
- Defence in depth:
|Layer|Measure|
|-|-|
|Feed|GitHub Packages serves only what `release.yml` published; no upstream sources|
|NuGet client|Package Source Mapping in `nuget.config`: `Moderato.*` → Moderato feed only|
|npm client|`.npmrc`: `@moderato-dev:registry=https://npm.pkg.github.com`|
|Public registries|Reserve `Moderato` everywhere (see below)|
|CI|Lock files on by default via `Moderato.Sdk`, locked mode in CI; pnpm `--frozen-lockfile`. Opt out: `ModeratoLockFiles=false` + reason + human approval|

## Reservation
1. Check availability: `nuget.org/packages?q=Moderato`, `npmjs.com/org/moderato-dev`. Taken → choose another prefix now.
2. nuget.org: create the `Moderato` organisation; request the `Moderato.*` prefix (mail account@nuget.org with owner and prefix); publish a placeholder `Moderato` package if the criteria require one.
3. npm: GitHub Packages needs the owner scope `@moderato-dev`; for npmjs.com create the `moderato-dev` organisation (reserves `@moderato-dev`).
4. Optional: same name for a GitHub organisation and a domain.

## Consequences
- Every project gets `nuget.config` and `.npmrc` from the template, with the GitHub Packages feeds and the token variable; generated with `--local-feed`/`--local-js`, the local packs instead.
