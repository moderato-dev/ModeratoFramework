# Maintaining Moderato

How the framework stays in sync, green and cheap to change. Workflow and commands: `CLAUDE.md`. Work and open decisions: GitHub Issues.

## Sync table
Everything an AI builds from must agree. Each row: the source of truth, what must match it, and what proves it.

|Source of truth|Must match|Check|
|-|-|-|
|Convention in a skill reference|checklist, Banking snippet, templates|analyzer or convention test where enforceable; `snippets --check`; docs-check (examples: bundled errors, `Match` one argument per line); `scripts/tests`|
|Banking code (compiled, tested)|code blocks in skills and docs that come from it|`snippets --check` (in docs-check)|
|UI contracts: TSDoc, tags (`src/web/packages/*-contracts`)|`react-frontend/references/components.md` + `components/<Name>.md`, `llms.txt` (Components), Storybook docs (`component-docs.gen.ts`, `Docs.gen.stories.tsx`; base package only): `node scripts/component-docs.mjs` writes them; examples = the first two uses in `<Name>.stories.tsx`|`component-docs --check` (in docs-check): no text or tag missing, nothing out of date|
|Package public API|`PublicAPI.Shipped.txt` / `PublicAPI.Unshipped.txt` per package, `<Package>.md`, skills|build: PublicApiAnalyzers RS0016/RS0017 (#10); package validation against the last release (`EnablePackageValidation` + baseline) is added at the first release|
|Templates and generators|`new-feature`/`new-module` skills, Ticketing; app template parameters → `moderato-app.schema.json`|`template-smoke`, `cli-smoke`; harness change requests (#61)|
|`version.json` (committed: `0.0.0-dev`, ADR-0038)|SDK, `@moderato-dev/*`, plugins, templates, devcontainer tag|`sync-version --check` (also fails on a committed real version)|
|Skills and plugins|`llms.txt` (not in git; `release.yml` makes it)|`build-llms-txt --check` (in docs-check): it can be generated, its links exist|
|ADRs|ADR numbers cited anywhere in the framework|docs-check|
|Analyzers and generators|rule ids named in skills and docs; convention checks named in `convention-tests.md`|docs-check; help-link tests (each diagnostic → its doc row)|
|OpenAPI documents of a host (per module and combined)|committed `openapi/*.json`, generated clients|CI drift check, `api:check`|

New package, and how to mark one that opens a door (ADR-0063): `src/README.md`, New package.

## Snippets
Code in skills comes from `tests/Banking`, never typed by hand. Banking holds only what a skill shows and the tests that prove it.
- Banking: `// <snippet:name>` … `// </snippet:name>` around the code (`<!-- … -->` in project files). Inside: `// <snippet-hide> text` … `// </snippet-hide>` shows one `// … text` line (`<snippet-hide:name>`: only in region `name`). XML doc comments are left out unless the start marker says `keep-docs`; a first `//` line becomes the caption after the file path.
- Doc: `<!-- snippet: name [name…] -->` on the line before a fenced block; `node scripts/snippets.mjs` rewrites the block. `--check` (docs-check) fails on drift, an unknown name or a region no doc uses.
- JSON (locales) cannot hold markers: those blocks stay hand-written.

## Checks: where each runs
A rule lives in a skill (prevention in the plan) and in a check (catching). Cheap checks run on every build; expensive ones may run later, as long as something catches them before code lands (#91).

|Where|Runs|
|-|-|
|IDE / every build|compiler, warnings as errors, `MOD` rules, CA rules, code style|
|Gate: CI builds, local verify (`dotnet build Moderato.slnx -p:ModeratoStrictAnalysis=true`)|+ gate-only analyzer rules (`Moderato.Strict.globalconfig`, none yet; `ContinuousIntegrationBuild` turns it on)|
|CI = PR gate, ready (non-draft) pull requests or on demand (`ci.yml`, fresh clone; never on push)|always: PR title (Conventional Commits, ADR-0015), version/docs/script checks (incl. package levels, ADR-0042). By changed path (`scripts/lib/ci-changes.mjs`): whitespace, strict .NET build + fast tests, OpenAPI drift (+ `pack-smoke` for packages/SDK/packing); frontend (`src/web`, `src/dotnet/Modules/*/web`) Prettier/typecheck/lint/test/size; the stories in a real browser (`src/web/packages/ui-*` and `account`, [below](#stories-in-a-real-browser)); `template-smoke` (templates, SDK, generator, packages the templates reference directly; deeper dependencies: nightly); `cli-smoke` (`Moderato.Cli`, the app template's parameters, `CLAUDE.md` and `.claude/`; other template files: nightly); E2E-fast (`e2e-fast.yml`, called: frontend, a module API, the sign-in, templates). `template-smoke` and E2E-fast also start `tools/E2eHost` (`run.mjs --check-host`), the host of E2E-full|
|On demand before a milestone ends or a release (`nightly.yml`, no schedule)|slow tests (SQL Server), Service Bus emulator, `pack-smoke`, `template-smoke`, `cli-smoke`, Ticketing (build, all tests, frontend), E2E-full (Service Bus + Hangfire)|
|On demand (`evals.yml`, capped)|skill evals with token counts per story (`claude/EVALS.md`): after a batch of skill/template changes, before a release, when trying another model|
|On demand|harness change requests on Ticketing (#61)|
|Dispatched (`release.yml`, no schedule, no tag trigger)|the release: version, stamp, pack, publish, image, public site, GitHub release ([Releases](#releases))|

### Stories in a real browser
Job `stories` (ADR-0060) = `node scripts/story-tests.mjs`, the same on every machine with Docker. It starts Chromium in the Playwright container, `test:stories` of each `ui-*` package and of `account` connects to it: each story, light and dark.
- axe (WCAG 2.2 AA, contrast included): a violation fails the story. Fix the token or the component; a fix bigger than a token gets its own issue.
- Screenshot: compared with `<package>/screenshots/<light or dark>/<story>.png`. A changed look fails, the generated `Docs/<Name>` pages included: another text in a contract = new images. Old, new and difference: artifact `stories` of the run, locally `<package>/test-results/stories/` (`-reference`, `-actual`, `-diff`).
- New images (new story, wanted change, newer Playwright): `node scripts/story-tests.mjs --update`, look at them, commit. Approving = committing. There is no other way: without the container (`pnpm --filter @moderato-dev/ui-tailwind test:stories`, needs `playwright install chromium`) only axe runs.
- Shared set-up: `src/web/packages/ui-story-tests` (private). The container follows its `playwright` version.

### Public site
`docs-site.yml` publishes https://moderato-dev.github.io/ModeratoFramework/ (GitHub Pages; paths and why: ADR-0016): called by `release.yml` after `publish`, not from `release/N.x`. It fails → the release stays valid.
- Again, or another version: Actions → Documentation site → Run workflow on `main` with the tag (`v0.1.0-preview.11` or later).
- Locally: `node scripts/docs-site.mjs` → `artifacts/docs-site/`. It fails when a page misses `noindex` or the site is above 1 GB. The job `stories` runs it on a pull request, without publishing.
- New part = one row in `docs-site/sections.mjs`: path, build command, output folder.
- Storybook: `src/web/packages/storybook-tailwind` (private), only `.storybook/`; `pnpm storybook` starts it. A new UI module: its contract stories in `main.ts`, its styles in `preview.tsx`, both packages in `dependencies` (`moderatoUi` binds nothing from `devDependencies`).
- Node, runner and actions are exact versions there: bump them with those of CI.

### Actions minutes (Free plan: 2,000 private Linux minutes/month, #133)
Guards: `cancel-in-progress` per workflow and PR/ref, no push triggers, drafts run nothing, path-based jobs, NuGet + pnpm store caches, `timeout-minutes` on every job. Branch protection requires only `PR gate`: a skipped (unaffected) job counts as passed, a failed or cancelled one (also the change detection) fails the gate.

Billed per job, rounded up to the minute (Linux 1x). Durations from the runs of 2026-12-16 (template-smoke from the nightly step, E2E-full not measured yet):

|Workflow: jobs|Run|Billed min|
|-|-|-|
|CI, docs/skills only: changes, PR title, checks, gate|~1 min|4|
|CI, .NET package: + .NET build/tests (5 min) + pack-smoke|~6 min|9|
|CI, JS package: + frontend (3 min) + E2E-fast (6 min)|~7 min|13|
|CI, UI package (`ui-*`): + stories (2-3 min, + the public site, not measured yet)|~7 min|16|
|CI, everything (`ci.yml`, change detection, SDK + templates + JS)|~8 min|28|
|E2E-fast on demand|6 min|6|
|Devcontainer image (PR touching it, release, or on demand)|5 min|6|
|Release: plan (1), stamp + pack (~6), publish (~1), image (5), public site (~4), GitHub release (1); not measured yet|~13 min|~18|
|Nightly on demand: slow + smokes (11), Ticketing (8), E2E-full (~10)|~11 min|~29|
|Evals on demand (capped `EVALS_RUNS_PER_WEEK`, timeout 300)|not measured|the run's full length|

Budget: 60 ready-PR runs a month at ~15 min (pushes to a ready PR re-run it; a superseded run is cancelled) = 900, 4 nightlies = 120, a few devcontainer builds = 20, 4-5 weekly releases (+ a preview or CVE patch) = ~85: ~1,135, leaving ~865 for evals (the one unbounded item: measure the first runs, lower the cap if needed). Keep PRs draft while iterating; mark ready to run the gate.

Until the first merge to `main` (no pull requests yet), the heavy workflows are dispatched by hand at the end of each milestone; dispatched from `main`, the nightly and the evals check out the branch in the repo variable `NIGHTLY_REF`. Devcontainer image: built on ready pull requests, published by a release or on demand (from `main`).

## Git and releases
The process runs through the temporary `moderato-way` plugin (`claude/plugins/moderato-way/README.md`).
Strategy and why: ADR-0038 (amendment 2026-12-22).

|Branch|From|Ends|
|-|-|-|
|`main`|—|permanent; only release pull requests|
|`feature/<release>`|`main`|deleted after its pull request merged (repository setting)|
|`fix/<issue>`|release branch|deleted once merged into it|
|`spike/<issue>-<name>`|any|deleted when the issue is implemented or refined; last commit noted on the issue|

- State lives in GitHub issues. Release = milestone (`0.1.0-preview.N`); priority = the issue field Priority (Urgent, High, Medium, Low); order = sub-issues and blocked-by.
- Commits carry `#<issue>`; no force-push.

## Releases
Only `release.yml` makes a version (ADR-0038, #106); committed files stay at `0.0.0-dev`.
- Weekly release: Actions → Release → Run workflow on `main` (channel `release`); also on `release/N.x` when it has backports. The version comes from the commits since the last tag (`!` → major, minor on 0.x; feat → minor; fix/perf/docs → patch); nothing releasable, or a breaking commit on `release/N.x` → it stops.
- Preview: the same on `main` with channel `preview` (`X.Y.0-preview.N`). Critical or high CVE: run it right after the fix merged, on every supported branch.
- No tag trigger: the workflow stamps and tags itself (a hand-pushed tag would carry `0.0.0-dev`). The next version counts from a release tag through its parent (the stamp commit is off the branch). Preview notes start at the last stable release, so each preview lists everything since then.
- Refused: another branch, a version that already has a tag or release. The `tag` job right after `plan` commits the stamped tree (`sync-version --set`, plus the generated `llms.txt`, also attached to the GitHub release) on a detached HEAD and pushes only that tag, so the tag (what the plugin marketplace installs from) carries the real version and no branch changes; a failed run: **re-run the failed jobs** (same tag and version; NuGet `--skip-duplicate`, npm skips existing versions); dispatching again would take the next number.
- Gate before publishing (#203): job `consumer-smoke` runs `scripts/release-smoke.mjs` on the packed artifacts: a throwaway NuGet folder and local npm registry (Verdaccio), no repo lockfiles, an empty folder, `Moderato.Cli new` with every required choice and `--mcp` (`consumerChoices`), then `dotnet build`, `dotnet test`, and in the frontend the first run plus the checks of the app's own CI, formatting and size budget included (`frontendSteps`). It fails → nothing is published (packages and tags are immutable). Once per release, not per PR.
- Before the first release (owner, once): turn on immutable releases (repository settings), and dispatch the devcontainer workflow once so `:0.0.0-dev` exists for the repo's devcontainer.

## Cadence
|When|What|
|-|-|
|Every issue|tests (rule: `dotnet-testing` skill, "When a test is needed"); `status/implemented` with commits + how it was verified; the deliver workflow closes it at release, once its tester passed it|
|Every milestone|summary on its lead issue, self-review, questions to the owner|
|Weekly|patch release; the weekly dependency PRs (Monday; Renovate, ADR-0037); triage new issues and gap entries|
|Critical CVE|patch release as fast as possible|
|Feature|ships with the next weekly release once verified|
|.NET / Node release|bump `global.json`, `DOTNET_SDK_VERSION`/`NODE_VERSION` in `src/devcontainer/Dockerfile` (the workflow publishes the image), CI|

Versions, support window (one month for the previous major) and breaking third-party packages: ADR-0038. App versions: ADR-0046.

## Dependency updates
- Dependency updates: Renovate (`renovate.json`, ADR-0037); dashboard issue in the repo. Dependabot only for alerts (repository setting, no `.github/dependabot.yml`; never dismissed). Never both bots.
- The app template ships its own `renovate.json` (#80): one `moderato` group, automerge off by default.
- Policy invariants are tested in `scripts/tests/renovate-config.test.mjs`; validate with `npx --package renovate renovate-config-validator`.

## Environment
- Reference environment: the devcontainer (`.devcontainer/`, ADR-0017). Measured: build + all tests with its SQL Server peak at 3.06 GiB on 2 vCPU.
- Its base image comes from `src/devcontainer/Dockerfile` (published to GHCR by `devcontainer-image.yml` on changes, version bumps and tags); `.devcontainer/` only builds `FROM` it. Testing a base change locally: `docker build -t ghcr.io/moderato-dev/moderato-devcontainer:<version> src/devcontainer`, then rebuild the devcontainer.
- SQL Server tests: `MODERATO_TEST_SQL`, else Testcontainers (2 GiB cap, 3 start attempts); in the devcontainer `eval "$(bash scripts/dev/start-sql.sh)"`. On a small host with parallel builds, start one SQL Server and set `MODERATO_TEST_SQL` for all runs: each test project otherwise starts its own container, and `sqlservr` exits at start (fatal error 0x2 / 0xC0000001) when memory runs out (#114). `template-smoke` already starts one container for all its slow stages (`scripts/lib/test-sql.mjs`). Service Bus emulator tests need a Docker host (`-p:ModeratoServiceBusTests=true`), so do the file storage tests on Azurite and RustFS (`-p:ModeratoStorageTests=true`) and the mail tests on Mailpit (`-p:ModeratoMailTests=true`).
- Local builds stay incremental across commits: the SDK embeds the commit hash only in CI (`ContinuousIntegrationBuild`).
- Inner loop (#128): build and test only the affected projects, with `--no-restore` (after one restore; again after changing a package reference) and `-p:RunAnalyzers=false` (source generators still run). Measured on a full rebuild of `tests/Banking/src/Banking/Banking.IntegrationTests` and its references: 18-20 s, 10 s with both. Keep the build server warm (no `build-server shutdown` without a feed change). Analyzers run in the gate: the strict solution build before committing.
- `template-smoke` reuses `.nuget-local/` and `.npm-local/` when their stamp (`.inputs-sha256`, written by `pack-local`/`pack-local-js`) matches the pack inputs in the working tree (everything except docs, skills, samples, tests (also those in `src/dotnet/Modules/`), scripts and CI; `scripts/lib/pack-inputs.mjs`); `--pack` always packs. It tests with `--no-build` after a build of the same tree and properties.
- Windows machines: put the repo on a Dev Drive, or exclude the repo, `~/.nuget/packages` and `dotnet`/`VBCSCompiler` from real-time scanning; builds are I/O-bound.
- A package change that the sample or templates need: `node scripts/pack-local.mjs` (+ `pack-local-js.mjs`), then `dotnet restore --force-evaluate` in `samples/Ticketing`. After changing feeds: `dotnet build-server shutdown`. The sample's `.pnpmfile.cjs` keeps local pack paths in its lock file relative; `lock-files.test.mjs` refuses machine paths (#474).
- Local packs keep the dev version (`0.0.0-dev`, `version.json`) with new content, so whatever consumes `.nuget-local/` (PackSmoke, Ticketing, apps generated with `--local-feed`, evals) extracts into `.nuget-local-packages/` next to it (`globalPackagesFolder` in its `nuget.config`), never into the shared `~/.nuget/packages`: parallel worktrees and agents don't collide. `pack-local` clears its Moderato packages and seeds third-party ones by hard link from the global folder. `NUGET_PACKAGES` overrides `globalPackagesFolder`: leave it unset. Hard links need one file system: when the global folder is elsewhere (devcontainer volume, repo on another Windows drive) there is no seed and the first restore downloads. Once, after upgrading from the old scripts: delete `~/.nuget/packages/moderato.*` (apps generated earlier with `--local-feed` keep resolving those stale packs until regenerated or given `globalPackagesFolder`).

## Working with agents
- One issue per step; commit after each green step, so an interrupted session loses at most one step.
- Long runs in the background with output to a log file; search the log instead of reading it.
- An agent's "all green" is not evidence: rerun the gates yourself after the last change.
- Report what did not run as "not run".
- Build a small consumer right after a new package; let the harness touch at least two modules and one production adapter before calling templates done.
- Heavy verification belongs in CI or the devcontainer, not on a machine where an IDE fights for memory.
