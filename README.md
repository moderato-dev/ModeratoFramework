# Moderato

Opinionated framework for business apps on .NET 11, React and Azure. Everything versions together (`version.json`).

## Goal
- Technical decisions are made once, here: an AI planning a story builds most of it from the skills, templates, generators and packages; only new or special requirements need input. Later: the ModeratoFactory (own repository, private), an AI factory that builds apps from specs on this framework.
- Self-improving: the framework guides the Factory, and every Factory project feeds back what is missing, wrong, unclear or token-expensive in the framework (#98).
- The main consumer is an AI working from the skills, so skills, templates, packages and examples stay in sync, enforced by checks.
- Low token cost to maintain, for the framework and for the apps built on it: rules go into generators, analyzers, convention tests and codemods; skills only explain what cannot be enforced.
- `tests/Banking` is compiled source for skill snippets, not a full app. `samples/Ticketing` is the harness: built from the skills and templates, it proves an app can be generated fast and stays maintainable and extendable; what is missing goes into its gap log.

## Contents
|Part|Where|Status|
|-|-|-|
|Conventions, examples, checklists (Claude Code plugins)|`claude/plugins/`, marketplace `.claude-plugin/marketplace.json`|Built: dotnet, react, engineering, azure|
|Decisions|`docs/adr/`|ADR-0001 to 0045, Accepted except 0011 (Experiment) and 0034, 0035 (moved to the ModeratoFactory repo)|
|MSBuild SDK `Moderato.Sdk`, analyzers|`src/dotnet/Tooling/Moderato.Sdk/`, `Moderato.Analyzers`|Built, packed locally (`pack-smoke`)|
|.NET packages (core, messaging, jobs, EF Core, ASP.NET Core, BFF, audit module, testing, layer bundles)|`src/dotnet/` (`src/README.md`)|Built, each with tests and a doc|
|JavaScript packages `@moderato-dev/*` (account, api, i18n, shell, ui-contracts, ui-tailwind, eslint-config, tsconfig, generators, size-budget; not published: ui-story-tests, storybook-tailwind)|`src/web/`|Built; `playground`, `features/demo`|
|`dotnet new moderato-app / -module / -feature`, `turbo gen moderato-feature`|`templates/`, `src/web/packages/generators`|Built, gated by `template-smoke`|
|Start CLI `dnx Moderato.Cli new <App>` (empty repository → app that builds)|`src/dotnet/Tooling/Moderato.Cli`|Built, gated by `cli-smoke`|
|Banking snippet library (compiled, tested source of the skill code)|`tests/Banking/`|Built: two aggregates with their endpoints, messaging, jobs, audit; its OpenAPI documents (`Banking.Host/openapi/`) are checked in|
|Ticketing sample (built with the templates and the plugins)|`samples/Ticketing/`|Built: three modules (Catalog, Reservations, Payments), frontend, Playwright flows, ADRs; gap log in `samples/Ticketing/docs/framework-gaps.md`|
|Project template (copyable files)|`templates/project/`|Built|
|Version sync, docs check, AI index, changelog|`scripts/`, `llms.txt` (made at a release, attached to it), `CHANGELOG.md`|Built|
|Skill evals|`claude/EVALS.md`|Built|
|CI|`.github/workflows/` (CI on ready PRs; on demand: nightly slow tests + smoke gates + Ticketing, evals, E2E), Dependabot; apps: `templates/app/.github/workflows/ci.yml`, `infra/`, `.github/pull_request_template.md`|Framework CI on GitHub Actions; the app template's GitHub Actions CI, security (PSRule on `infra/`) and Bicep have not run|
|Public site: home and the Storybook of the Tailwind adapter (ADR-0016)|`docs-site/`, https://moderato-dev.github.io/ModeratoFramework/|Built; published by the next release|
|Framework documentation on the site, remote MCP (ADR-0016)|—|Planned|

## Not yet verified
- Nothing deployed to real Azure: Bicep, Service Bus roles.
- The app template's devcontainer image is not built.
- The BFF is not tested against Entra.
- Hangfire with several processes.
- `dotnet publish` with the frontend.
- The app template's `ci.yml` and `security.yml` (PSRule on `infra/`) and `infra/main.bicep` have not run on GitHub or in Azure.

## Principles
1. Platform first: standard .NET / ASP.NET Core / React; nothing paid by default.
2. No magic: explicit code, no scanning or hidden conventions.
3. Generators first, AI second.
4. Strict by default: nullable, warnings as errors, analyzers.
5. Feedback close to the code: IDE → commit hook → build → PR.
6. The framework grows: general feedback becomes a rule, check or skill.

## Start an app
```bash
dnx Moderato.Cli new <App>                 # in an empty repository: generate, configure Claude Code, first build
```
Parameters, non-interactive use (`--yes`, `--from <file.json>`) and the plan (`--dry-run`): [Moderato.Cli](claude/plugins/moderato-dotnet/skills/packages/references/Moderato.Cli.md).

## Plugins
```bash
claude plugin marketplace add moderato-dev/ModeratoFramework --sparse .claude-plugin claude/plugins
claude plugin install moderato@moderato     # bundle: all plugins
claude --plugin-dir ./claude/plugins        # local development
```
New projects enable them via `templates/project/.claude/settings.json`.

## Licence
- Moderato is free to use, also for closed commercial apps: [FSL-1.1-ALv2](LICENSE). Not allowed: offering it, or something much like it, as a competing product. Each version becomes Apache 2.0 after two years.
- An app you build with Moderato is yours. The code that the templates, generators and skill examples put in it has no conditions: [MIT-0](templates/LICENSE).
- [Contributing](CONTRIBUTING.md) · [Report a security problem](SECURITY.md)
