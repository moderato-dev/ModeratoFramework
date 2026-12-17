---
name: git-workflow
description: Applies Moderato git and pull request conventions - ticket-based branch names, Conventional Commits, release and hotfix cascade, PR rules, auto-merge whitelist. Use when creating branches or commits, preparing a pull request, doing a hotfix or judging auto-merge.
---

# Git workflow

No code without a ticket; every PR links one.

|Branch|From|Into|
|-|-|-|
|`feature/<ticket>-<summary>`|`develop`|`develop` (PR)|
|`bugfix/<ticket>-<summary>`|`develop`|`develop` (PR)|
|`release/<major>.<minor>.<patch>`|`develop`|live|
|`hotfix/<ticket>-<summary>`|live release|new patch release (PR)|

- Hooks block commits on `develop`, `main`, `release/*` and enforce Conventional Commits (`feat(accounts): …`).

## Hotfix
1. `release/1.4.1` from live `release/1.4.0`.
2. Fix on `hotfix/…` → PR into `release/1.4.1`.
3. Cascade: every newer release branch still in a stage (oldest first), then `develop`. Mandatory; a pipeline may open the next PR.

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
