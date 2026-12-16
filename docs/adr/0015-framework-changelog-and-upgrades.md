# ADR-0015: Changelog and upgrades

Accepted · framework · 2026-12-08

Amendment decided 2026-12-16: GitHub squash merges (no Azure DevOps prefix to strip); release cadence and versioning per ADR-0038

## Context
- Release notes must be readable by people; upgrades with breaking changes must be repeatable, preferably by AI and tools.
- Azure DevOps prefixes squash/merge commits with "Merged PR <nr>:".

## Decision
- Feature/bugfix PRs are **squash merged**; the **PR title** is the commit message and the changelog line → Conventional Commits, written for readers: `feat(results): add Result.Ensure for guard chains`. Scope = package.
- Breaking: `!` in the PR title (`feat(results)!: …`) **and** an upgrade guide `versions/<version>.md` in the `upgrade` skill.
- Changelog generated with git-cliff (`cliff.toml`): strips the Azure DevOps prefix, skips non-conventional merge commits, groups Breaking / Features / Fixes per scope. Start here; extend the template when readers need more.
- Upgrades: deterministic first via code fixes in `Moderato.Analyzers` (`dotnet format analyzers --diagnostics MOD…`); the guide lists only manual steps; the `upgrade` skill walks all guides between current and target version.

## Consequences
- PR title check in the pipeline (Conventional Commits). Hooks keep branch commits clean, but only the PR title reaches `develop`.
