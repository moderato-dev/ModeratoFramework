# Backlog (seed)

Temporary: everything from the handoff review of 2026-12-15, to be imported into GitHub Issues; then this file, `REVIEW-TODO.md` and the open part of `HANDOFF.md` go.

## How the backlog is maintained
- Home: GitHub Issues + one GitHub Project (Inbox → Ready → In progress → Done). One issue = one closed step (one package, one gap, one decision).
- Labels: `area/*` (sdk, analyzers, results, ids, messaging, jobs, aspnetcore, efcore, bff, multitenancy, modularity, frontend-ui, i18n, api-client, templates, skills, harness, ci, docs), `type/*` (bug, feature, decision, docs, research, chore), `adr/NNNN`.
- Milestones: M1 Baseline green · M2 Sync and docs · M3 Decisions applied · M4 Ready for the first app · Later.
- Every issue: why, done-when, links (ADR, code, gap entry). Decisions stay in ADRs; the issue links them.
- Feeds: the Ticketing gap log, `framework-feedback` skill, canary tests and Dependabot, review findings. Weekly triage of Inbox.

## M1 Baseline green
- [ ] Install .NET 11 SDK (11.0.101) on the cloud VM or run in the devcontainer; full verification: `dotnet test --solution Moderato.slnx -p:ModeratoSlowTests=true`, `pack-smoke`, `template-smoke`, `pnpm test/lint/typecheck`, every Ticketing test project, e2e flows. Fix what is red.
- [x] Fresh clone: JS CLI entry points were git-ignored by the .NET `bin/` rule (6046a2f).
- [ ] Re-measure devcontainer memory for build + tests + agent (ADR-0017 open point).
- [ ] GitHub Actions: PR (build, fast tests, docs-check, pnpm checks, fresh clone), nightly (slow tests, pack-smoke, template-smoke), weekly/manual (harness, Ticketing e2e). Dependabot for nuget, npm, docker, actions.
- [ ] Branch protection on a private repo: GitHub Pro/Team or go public.

## M2 Sync and docs
- [ ] Rewrite `CLAUDE.md`: repo map, change-impact rules (which places a change touches), commands, pitfalls.
- [ ] `docs/MAINTAINING.md`: sync table (source of truth → must match → check), gates, cadence; move lasting parts of `HANDOFF.md`; remove `HANDOFF.md`.
- [ ] Banking → compiled snippet library; snippet-sync script injects regions into skills/docs, `--check` in docs-check; delete code no skill shows.
- [ ] Every `MOD`/`MODL` diagnostic gets a help link to its ADR (the "why" stays findable).
- [ ] docs-check: cited ADRs exist; rule → enforcement table verified.
- [ ] Public API tracking for packages (API changes visible in diffs).
- [ ] `docs/README.md` roadmap is stale (Ticketing "Next").
- [ ] Measure tokens per Ticketing story (EVALS) as the maintainability metric.
- [ ] Base devcontainer image on GHCR (`moderato-devcontainer:<version>`, `devcontainer.metadata` label); framework, template and Ticketing `FROM` it; Dependabot bumps the tag.

## M3 Decisions applied
### Backend
- [ ] ADR-0005: `<App>.Migrator` executable + `<M>.Database.Migrations` projects (no FluentMigrator in host or production assemblies); framework table scripts out of the EF packages; `SchemaAssert.MatchesModel<TDbContext>()` generated per DbContext.
- [ ] ADR-0018 amendment: error kinds as boundary-free base records (`NotFound`, `InvalidReference`, `StateConflict`, `RuleViolation`, `Invalid`, `Concurrency`); specific errors inherit one (analyzer); `problems.From` with per-endpoint override; boundary maps fields (REST, GraphQL, import). Later C (module overrides), B only if needed.
- [ ] Convention: guard-clause statement on its own line (`if (x)` ↵ `return y;`): skill, checklist, example, enforcement.
- [ ] ADR-0019 amendment: `static abstract MessageType` (split `IIntegrationEvent` / `IIntegrationEvent<TSelf>`); `.On<T>().HandleWith<THandler>()` with constraint; no lambda form until needed; checks for unregistered handlers and unpublished subscriptions; CAP/Rebus/Brighter in Rejected.
- [ ] Module edges: core + web layer + worker layer (open for more edges); optional `<App>.Worker` host (`--worker`); Service Bus between processes.
- [ ] Dead letters: `IDeadLetters` (messages) and `IDeadJobs` (jobs) per adapter with contract tests; port carries a source (module/service).
- [ ] `Moderato.Modules.Platform` (module name `moderato-platform`): QUERY/replay/discard, host-scoped, system-admin permission, audited; host command `dead-letters list|replay`; frontend `@moderato/module-platform`; route to decide. Later: backend aggregator for microservices, admin dashboard (backlog, job status, health).
- [ ] Reusable modules = NuGet + npm with own generated API client; Audit module gets its frontend half.
- [ ] ADR-0020 amendment: job name as forced static member (`.AddJob<TJob>()`); jobs return an outcome instead of throwing on conflict.
- [ ] Samples: drop `ArgumentNullException` checks (CA1062 is off) and one-line if-returns.
- [ ] ADR-0021: analyzer + convention test "one SaveChanges per use case"; mail and external calls pass `MessageId` as idempotency key where supported.
- [ ] ADR-0022: Banking wording → snippet source.
- [ ] ADR-0023: `AddStronglyTypedIds(params catalogs)`, catalog `<Assembly>StronglyTypedIds.Catalog`, attribute `[StronglyTypedId]`, only `readonly partial record struct`; Guid kinds explicit: V4, V7, SqlServerSequential (failing test for SQL Server order first; Banking `PK_Accounts`).
- [ ] Value-object generator `[ValueObject]` + own `Validate` → Create, parsing, JSON, EF, OpenAPI; members written by hand are never generated. TenantId becomes one.
- [ ] Naming: every DI registration `Add*`.
- [ ] ADR-0024 split: multi-tenancy ADR + docs (tenant ID = DNS label, unique, immutable; display name free) and modularity ADR + docs (module names, reusable `moderato-<x>`).
- [ ] ADR-0025: `Idempotency-Key` as RFC 9651 sf-string; problem `type` URIs + `Link rel="describedby"`; OpenAPI documents expiry, fingerprint, replay header.
- [ ] MOD0201: allow `Was`/`Had` for all booleans.
- [ ] CA1508: test whether the widening-operator pattern avoids the false positive; else targeted fix in Moderato.Analyzers/SDK.
- [ ] Drop `Moderato.Functions` from docs and overview.
### Frontend
- [ ] ADR-0026: shell ships session keep-alive, expiry pop-up, re-login in a new tab without losing form state; dirty-state navigation guard by default. Lifetimes already configurable (`Moderato:Bff`).
- [ ] BFF gaps: logout started by the IdP, server-side session store, translations of the two codes, callback error handling, role → permission mapping for JwtBearer.
- [ ] ADR-0027 split into: tokens + themes (light/dark/auto; missing today) · UI contracts + adapters · i18n · API client generation · bundle and loading.
- [ ] UI registry: `eager`/`lazy` registration, app overrides and app contracts (from an earlier repository `catalog-core`). Proven: lazy `DateField` alone cut the playground entry chunk from 229 to 150 kB gzip.
- [ ] TanStack Router `autoCodeSplitting` + `defaultPreload: 'intent'`.
- [ ] i18n: ICU via libraries (FormatJS `intl-messageformat`; a .NET library), shared test cases run on both sides; validation stays. Fix: dynamic keys reported as unused.
- [ ] API client: openapi-typescript/openapi-fetch are in maintenance mode (no QUERY): evaluate @hey-api/openapi-ts, orval, Kiota on OpenAPI 3.2 + QUERY; replace.
- [ ] QUERY (RFC 10008): use .NET 11 native support where possible (compare own `MapQuery`); workaround for aspnetcore#65801 (build-time ignores `OpenApiVersion`).
- [ ] Canary tests (`test.fails`) for every temporary workaround, so upstream support turns them red.
- [ ] Evaluate `size-limit` vs own `moderato-size`.
- [ ] No styling in feature components; design system per UI/UX best practice; screens from few components.
- [ ] `@moderato/ui-contracts`: toggle button, date-time field, money formatting.
- [ ] New ADR: PWA, staying signed in app-like.

## M4 Ready for the first app
- [ ] Analyzers or convention tests: `.Audited` on writing endpoints, `RequireIdempotencyKey` on creates, idempotent handlers; `EveryAggregateHasAuditConfiguration` usable.
- [ ] AsyncAPI generator + generated flow overview (publishes, subscribes, schedules) from the messaging registry.
- [ ] SDK: copy XML docs of NuGet packages to output; don't copy third-party pins into every app.
- [ ] `Layer` package for `.Module` and for `Domain.Shared`.
- [ ] OpenAPI: neutral `ProblemDetails.type` example (now a Banking code).
- [ ] Testing: shared `SendAsync(method, route, body)` helper (CA1054/CA2000/CA1812 in every app).
- [ ] `moderato-feature`: single-resource read (GET + HEAD + ETag), QUERY lookup; no domain test for queries; permissions per the pending decision.
- [ ] Templates: tenant names in one place; Playwright scaffold; host OpenAPI document instead of placeholder per feature.
- [ ] Skills: feature on an existing aggregate; use case changing one aggregate and creating another; unions with `?:` and null (CS8604); `PerTenant` job fan-out; package namespaces findable; frontend TDD order (test red, then page).
- [ ] Never tried: deploy to Azure (Bicep, Service Bus roles), build the devcontainer image, harness in Container App Jobs, BFF against Entra, BFF login in a real browser, Hangfire with several processes, `dotnet publish` with frontend, the pipeline YAML.

## Harness (Ticketing)
- [ ] Prove maintainability and extendability (change requests on the existing app) and fast build-from-scratch with generators; repeatable spec.
- [ ] Saga-like processes: owner reviews the code first (`REVIEW-TODO.md`), then decide A/B/C.
- [ ] Sample defects: no overlap constraint in Catalog; duplicate discount code gives 500 instead of 409; `FindPerformances` without status filter; `OrderListItem` without performance title; FakePsp without return URL and tests; one zone per hall in the UI; discount code not limited per performance.
- [ ] The 21 open entries of `samples/Ticketing/docs/framework-gaps.md`.

## Still to decide
- [ ] ADR 0028–0033, sample ADRs 0001–0003, permission granularity, Keycloak dev secret location.
- [ ] Route of reusable modules (`/moderato-platform`, `/platform` or `/moderato/platform`).

## Later
- [ ] Per-tenant theming / white label (needs tenant management).
- [ ] Prebuilt screens (table with paging, search, filter linked to the backend).
- [ ] Module Federation, only with several teams or separately deployed modules.
- [ ] Publish packages to the feeds (NuGet, npm).
- [ ] Docs site + remote MCP (ADR-0016); security deep dive (OWASP ASVS 5.0); deterministic outer harness; ModeratoFactory.
