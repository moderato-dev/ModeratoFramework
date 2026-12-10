# Moderato

Opinionated framework for business apps on .NET 11, React and Azure. Everything versions together (`version.json`).

## Contents
|Part|Where|Status|
|-|-|-|
|Conventions, examples, checklists (Claude Code plugins)|`claude/plugins/`, marketplace `.claude-plugin/marketplace.json`|0.1.0|
|Decisions|`docs/adr/`|0.1.0|
|Project template|`templates/project/`|0.1.0|
|MSBuild SDK `Moderato.Sdk`|`src/dotnet/Moderato.Sdk/`|0.1.0, built and packed locally (`pack-smoke`)|
|Version sync / check|`node scripts/sync-version.mjs [--check]`|0.1.0|
|Skill evals|`claude/EVALS.md`|0.1.0|
|Docs check · AI index · changelog|`node scripts/docs-check.mjs` · `llms.txt` (`build-llms-txt.mjs`) · `CHANGELOG.md` (`npx git-cliff -o CHANGELOG.md`)|0.1.0|
|.NET packages|`src/` (`src/README.md`)|Skeletons, build infrastructure in place|
|`dotnet new` / `turbo gen` templates|`templates/`|Planned (`docs/README.md`)|

## Principles
1. Platform first: standard .NET / ASP.NET Core / React; nothing paid by default.
2. No magic: explicit code, no scanning or hidden conventions.
3. Generators first, AI second.
4. Strict by default: nullable, warnings as errors, analyzers.
5. Feedback close to the code: IDE → commit hook → build → PR.
6. The framework grows: general feedback becomes a rule, check or skill.

## Plugins
```bash
claude plugin marketplace add <git-url-of-this-repo>
claude plugin install moderato@moderato     # bundle: all plugins
claude --plugin-dir ./claude/plugins        # local development
```
New projects enable them via `templates/project/.claude/settings.json`.
