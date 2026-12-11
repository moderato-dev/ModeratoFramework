# Moderato

Opinionated framework for business apps on .NET 11, React and Azure. Everything versions together (`version.json`).

## Contents
|Part|Where|Status|
|-|-|-|
|Conventions, examples, checklists (Claude Code plugins)|`claude/plugins/`, marketplace `.claude-plugin/marketplace.json`|Built: dotnet, react, engineering, azure|
|Decisions|`docs/adr/`|ADR-0001 to 0033; 0017-0033 Proposed, awaiting review|
|MSBuild SDK `Moderato.Sdk`, analyzers|`src/dotnet/Moderato.Sdk/`, `Moderato.Analyzers`|Built, packed locally (`pack-smoke`)|
|.NET packages (core, messaging, jobs, EF Core, ASP.NET Core, BFF, audit module, testing, layer bundles)|`src/dotnet/` (`src/README.md`)|Built, each with tests and a doc, except `Moderato.Functions` (not built)|
|JavaScript packages `@moderato/*` (api, i18n, shell, ui-contracts, ui-tailwind, eslint-config, tsconfig, generators, size-budget)|`src/js/`|Built; `apps/playground`, `features/features-demo`|
|`dotnet new moderato-app / -module / -feature`, `turbo gen moderato-feature`|`templates/`, `src/js/packages/generators`|Built, gated by `template-smoke`|
|Banking reference application (proves packages + templates)|`tests/Banking/`|Built: two aggregates, messaging, jobs, audit, 12 endpoints; its `openapi/` document is checked in|
|Ticketing sample (built with the templates and the plugins)|`samples/Ticketing/`|Built: three modules (Catalog, Reservations, Payments), frontend, Playwright flows, ADRs; gap log in `samples/Ticketing/docs/framework-gaps.md`|
|Project template (copyable files)|`templates/project/`|Built|
|Version sync, docs check, AI index, changelog|`scripts/`, `llms.txt`, `CHANGELOG.md`|Built|
|Skill evals|`claude/EVALS.md`|Built|
|CI|`azure-pipelines.yml`, `templates/app/azure-pipelines.yml`|Written, never run|
|Docs site, remote MCP (ADR-0016)|—|Planned|

## Not yet verified
- Nothing deployed to real Azure: Bicep, Service Bus roles.
- The app template's devcontainer image is not built.
- The BFF is not tested against Entra.
- Hangfire with several processes.
- `dotnet publish` with the frontend.
- The Azure Pipelines YAML files have not run.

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
