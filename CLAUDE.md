# Moderato (framework repository)

Framework for .NET 11 / React / Azure apps; its main consumer is an AI building from the skills. Goal: `README.md` (Goal). Decisions: `docs/adr/`. Maintaining: `docs/MAINTAINING.md`.
Load the own plugins while working here: `claude --plugin-dir ./claude/plugins`; `.claude/settings.json` registers this repo as the `moderato` marketplace, enables its plugin and allows only read, build and test commands (owner-approved; the owner changes it).

## Repo map
|Path|What|
|-|-|
|`claude/plugins/`|Skills, references, checklists: the conventions apps are built from|
|`src/dotnet/<Group>/`|`Moderato.*` packages; `Moderato.Sdk`, analyzers in `Tooling/` (`src/README.md`)|
|`src/dotnet/Modules/<Module>/`|A family: its libraries and its framework module `Moderato.Modules.<Module>*` with tests and its frontend `web/` (`@moderato-dev/module-*`, ADR-0012)|
|`src/web/`|Shared `@moderato-dev/*` packages, playground|
|`templates/`|`dotnet new moderato-app/-module/-feature`, copyable project files|
|`tests/`|Package tests (a module's: in its folder); `tests/Banking` = compiled source of the skill snippets (not an app); `tests/PackSmoke`|
|`samples/Ticketing/`|Harness: built from skills + templates only; gaps become issues|
|`docs/adr/`|Why (skills cite the number)|
|`scripts/`, `.github/`|Version sync, docs check, pack, smoke gates, release (`release.yml`); CI = PR gate (ready PRs, affected jobs only; pack/template smoke, E2E-fast by path), on-demand nightly/evals/E2E-full, Dependabot, issue templates|

## Change impact
|You change|Also update|Gate|
|-|-|-|
|Convention (rule)|skill reference, checklist, Banking snippet, analyzer or convention test (help link → ADR)|tests, docs-check|
|Banking code inside a snippet region|`node scripts/snippets.mjs` (rewrites the skill blocks)|Banking tests, docs-check|
|Package public API|`PublicAPI.Unshipped.txt` (RS0016/RS0017 fail the build until it matches), `<Package>.md`, skills that use it, Banking snippet; breaking → `!` + upgrade guide|build, `pack-smoke`|
|Template or generator|`new-feature`/`new-module` skill; an app template parameter → `moderato-app.schema.json` (`Moderato.Cli`)|`template-smoke`, `cli-smoke`|
|`Moderato.Sdk` props/targets|`Moderato.Sdk.md`, `scripts/tests/sdk.test.mjs`|`pack-smoke`, `template-smoke`|
|Framework decision|ADR (`write-adr`)|docs-check|
|Skill or plugin|— (`llms.txt` is made at a release)|docs-check|
|New convention test or rule|every module: Banking, each Ticketing module, the module template|convention tests|
|A type other packages use|tests of every package that uses it|their tests|
|Names, registrations, scripts|—|`node --test "scripts/tests/*.test.mjs"`|

## Workflow
- Backlog: GitHub Issues. A milestone is a release (`0.1.0-preview.N`, or a phase until sliced); issue field Priority; labels `area/*`, `type/*`, `adr/NNNN`, `status/*`. Work the oldest open release, highest priority first. Git and releases: `docs/MAINTAINING.md`.
- One issue = one closed step, with its tests, on `fix/<issue>` from the release branch; `#<issue>` in every commit. Delete merged branches.
- Status: `status/in-progress` while working → comment the commits and how it was verified → `status/implemented`; the owner confirms and closes. `status/blocked` + a comment when the owner must decide.
- End of a release: summary on its tracking issue, self-review, publish the preview, then the next release.
- Issue title = PR title = changelog line (Conventional Commits). Open choice → `type/decision` issue; the ADR settles it.
- Found while working on an issue (gap, bug) → fix it in that issue and add it to its "Done when". New issue from a template only when it is unrelated, an owner decision or too big for one step. Never hide a framework gap with a workaround in a sample.
- Report what did not run as "not run"; never reuse results from before a change.

## Commands
```bash
dotnet build Moderato.slnx                # 0 warnings: warnings are errors
dotnet build Moderato.slnx -p:ModeratoStrictAnalysis=true   # verify: + gate-only analyzer rules (as CI)
dotnet build tests/<Name> --no-restore -p:RunAnalyzers=false   # inner loop: affected projects only, about half the time (docs/MAINTAINING.md)
dotnet test --solution Moderato.slnx      # fast tests; one project: dotnet test --project tests/<Name>
dotnet test --solution Moderato.slnx -p:ModeratoSlowTests=true   # + SQL Server tests (MODERATO_TEST_SQL, else Testcontainers)
dotnet test --project tests/Moderato.Messaging.AzureServiceBus.Tests -p:ModeratoServiceBusTests=true   # + Service Bus emulator (Docker host only)
node scripts/pack-smoke.mjs               # gate for package changes: pack + build a consumer of the packed SDK
node scripts/template-smoke.mjs           # gate for template changes (slow): generate app + module + feature, build, test; reuses current packs (--pack forces)
node scripts/cli-smoke.mjs                # gate for Moderato.Cli: dnx the packed tool with --from in a fresh repo, first build
(cd samples/Ticketing && node scripts/e2e/run.mjs --affected)   # E2E-fast after a ticket (MODERATO_TEST_SQL, local packs); all areas: no option
node scripts/new-package.mjs <Name>       # new package skeleton (src/README.md)
dotnet format whitespace Moderato.slnx --verify-no-changes   # CI check; without --verify-no-changes it fixes
pnpm format:check && pnpm typecheck && pnpm lint && pnpm test   # src/web, module web/
node scripts/docs-check.mjs               # also sync-version, snippets and build-llms-txt --check
node scripts/snippets.mjs                 # inject Banking regions into skill code blocks (docs/MAINTAINING.md, Snippets)
node --test "scripts/tests/*.test.mjs"    # script tests
node scripts/evals.mjs --only <id>        # skill eval with token counts (claude/EVALS.md; uses your Claude login)
```

## Rules
- Before coding: read `.claude/workflows/review-lessons.md` (findings reviews keep raising); get it right first, not at review.
- Tests: new behaviour has good tests, in any order, same commit is fine; a bug fix shows once that its test fails without the fix; docs, moves and clean-up need no new test. Reviewers judge the tests, not the commit order. Class + test names read as a specification.
- Follow the plugins' conventions; this repo eats its own cooking.
- One version for everything: `version.json` + `node scripts/sync-version.mjs`; committed it stays `0.0.0-dev`, only `release.yml` makes a version (ADR-0038).
- Docs: one home per fact (`docs/README.md`), same commit as the code, short. Run `node scripts/docs-check.mjs` before committing.
- Terms: `docs/GLOSSARY.md`; native .NET terms and APIs first.
- Long builds/tests: in the background, output to a log file, then search it.

## Pitfalls
- Changed a NuGet feed or `nuget.config`: `dotnet build-server shutdown` (a reused MSBuild node caches a failed SDK resolution).
- Ticketing consumes local packs: `node scripts/pack-local.mjs` (+ `pack-local-js.mjs`), then `dotnet restore --force-evaluate` in the sample; don't commit the Moderato hash churn in its lock files (#77).
- Local packs never touch `~/.nuget/packages`: their consumers extract into `.nuget-local-packages/` (`globalPackagesFolder` in their `nuget.config`; `pack-local` clears and hard-link-seeds it). Don't set `NUGET_PACKAGES` (it overrides that) and never clear the global cache.
- Testcontainers SQL Server exits at start (0xC0000001) under parallel load on a small host: start one SQL Server and set `MODERATO_TEST_SQL` (#114).
- Tests: never mix a fake clock with `TimeProvider.System` (date bombs).
