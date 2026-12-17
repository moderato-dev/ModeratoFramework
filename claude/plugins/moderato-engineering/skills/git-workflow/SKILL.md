---
name: git-workflow
description: Applies Moderato git and pull request conventions - ticket-based branch names, Conventional Commits, tag-based releases (CalVer), deployments per environment, hotfix cascade, PR rules, auto-merge whitelist. Use when creating branches or commits, preparing a pull request, doing a hotfix or judging auto-merge.
---

# Git workflow

No code without a ticket; every PR links one.

|Branch|From|Into|
|-|-|-|
|`feature/<ticket>-<summary>`|`develop`|`develop` (PR)|
|`bugfix/<ticket>-<summary>`|`develop`|`develop` (PR)|
|`hotfix/<year>.<n>`|live tag `v<year>.<n>.0`|tag `v<year>.<n>.<patch>`, then cascade|

- Hooks block commits on `develop`, `main`, `hotfix/*` and enforce Conventional Commits (`feat(accounts): …`).

## Release and deploy (ADR-0046)
- Version = git tag `v<year>.<n>.<patch>` (CalVer), computed by MinVer; never a version file or `-p:Version=`. Release = tag a `develop` commit: `git tag v2026.3.0 && git push origin v2026.3.0`.
- The pipeline deploys the tag per environment/ring and records a GitHub Deployment; the latest successful one per environment is what is live.

## Hotfix
1. `hotfix/2026.3` from the live tag `v2026.3.0`.
2. Fix on `bugfix/<ticket>-…` → PR into `hotfix/2026.3`; tag `v2026.3.1` deploys it.
3. Cascade: every newer hotfix branch still deployed somewhere (oldest first), then `develop`. Mandatory; a pipeline may open the next PR.

## PRs
- Feature/bugfix PRs are squash merged: the **PR title** becomes the commit and the changelog line (ADR-0015). Conventional, for readers: `feat(results): add Result.Ensure for guard chains`; scope = package or module.
- Breaking: `!` in the title (`feat(results)!: …`) + upgrade guide (`upgrade` skill, `versions/<version>.md`).
- Fixed template; every AI comment resolved (fixed or consciously closed) before merge; wrong feedback → `framework-feedback`.
- New package or major upgrade → human.

## Auto-merge (ADR-0010): only if all hold, else human
1. One module, under agreed size.
2. No contracts, auth, migrations, Bicep, pipelines, framework files.
3. No new package or major upgrade.
4. Patch update, bugfix with red→green test, or small change on an existing pattern.
5. All checks + smoke tests green, comments resolved.
6. If UI changed: Storybook builds and every story passes the jsdom axe test.
