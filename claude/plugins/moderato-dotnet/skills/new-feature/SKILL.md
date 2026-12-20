---
name: new-feature
description: Scaffolds and implements a new backend use case (vertical slice) in a Moderato module, test-driven, from the dotnet new template. Use when asked to add a feature, use case, endpoint or operation to a module.
argument-hint: "<Module> <UseCase> <Aggregate> command|query"
---

# New use case

1. **Generate** (app root): `dotnet new moderato-feature -n <UseCase> --module <Module> --aggregate <Aggregate> --kind command|query [--area <Area>] [--allow-anonymous]`
   - `--allow-anonymous`: `.AllowAnonymous()`, no permission class, an `OverHttp` test that anyone gets the response. Always in an app generated with `--auth none` (ADR-0036: its convention test `ServingWithoutSignIn` fails on an endpoint that requires authorization); in an app with sign-in only for a deliberately public endpoint.
   - Creates in `<Module>.Application.Contracts` (request/response or query/item, `<UseCase>Permissions.Required` = `<module>.<area>.<action>`, the use case without the area noun: `CreateHall` → `catalog.halls.create`; a use case named exactly like the area or aggregate keeps its full name: `Products` → `catalog.products.products`), `Domain.Shared` (error + use-case `union` for a command), `Application` (handler, throws `NotImplementedException`), `Api` (endpoint), and tests that fail first, on purpose: `<UseCase>Rules` (`Assert.Fail`, domain tests) and the success case of `<UseCase>OverHttp` (integration). `--area` defaults to the aggregate + `s`.
   - Routes are the resource routes of the area, relative to the module: command `POST /<area>`, query `GET /<area>` (`/halls`, not `/halls/create-hall`); the host mounts the module at `/api/<module>` (`POST /api/catalog/halls`). The response and items use the typed id `<Aggregate>Id` (`[StronglyTypedId(GuidKind.SqlServerSequential)] public readonly partial record struct <Aggregate>Id(Guid Value);` in `Domain.Shared`: create it first if the aggregate is new, and uncomment `services.AddStronglyTypedValues(<Module>StronglyTypedValues.Catalog)` in the module's `Install`: without it the id is documented as an object). Reads of one resource (GET + HEAD + ETag, `QUERY` lookups), actions (`POST /<area>/{id}/<action>`) and further commands on the same area: change the generated route and shape by hand ([api.md](../dotnet-backend/references/api.md)); a second feature on one area collides on the same route until you do.
   - Template missing: copy the shape from `dotnet-backend/references/example-application-api.md` and tell the user.
2. **Wire** (the comment atop the generated endpoint lists it; delete the comment after): `services.AddScoped<<UseCase>Handler>()` in `Install` and `.Map<<UseCase>Endpoint>()` in `MapEndpoints` of `<Module>Module`; add `<UseCase>Permissions.Required` to `<Module>Permissions.All`; command: add the placeholder error's translation to every `locales/*.json`; later your own `audit.*` keys; a migration when rows change.
3. **Clarify**: list rules, errors and the one aggregate that changes. Ask if unclear.
4. **TDD**: replace the failing `<UseCase>Rules` by one failing domain test per rule → code → green (`FakeTimeProvider`, `AssertFailure().Is<T>()`); then make `<UseCase>OverHttp` pass.
5. **Complete**, as a checklist:
   - [ ] each error a `sealed record` of its kind (`NotFoundError`, `InvalidReferenceError`, `StateConflictError`, `RuleViolationError`, `InvalidError`, `ConcurrencyError`), in the use-case `union`, one cast per return; endpoint `problems.From(error)`, overrides (field names) in a switch above `_ => problems.From(error)`
   - [ ] data annotations + `/// <example>` on contracts, text lengths from `StringLengths` (`[MaxLength(StringLengths.Name)]`; a module constant only where different); `[StronglyTypedId]` types, not primitives, in routes and contracts
   - [ ] translations for new error and audit keys, all languages
   - [ ] `.Audited(key, lambda)`, `RequireAuthorization(...)` (`AllowAnonymous()` without sign-in), `.RequireIdempotencyKey()` (create), `.RequireIfMatch()` (PUT) or JSON Patch (`test` + `replace`)
   - [ ] end-to-end area: the area of the frontend feature (`pnpm gen:feature` added `@<feature>` to `src/js/apps/e2e/areas.json`) lists this module's folder (`src/<Module>/`), so a backend change selects its flows with `node scripts/e2e/run.mjs --affected`
   - [ ] paging for lists (`PageRequest`, `PagedResult`); query: read store with `WhereIf` + `ToPagedResultAsync` ([data-access.md](../dotnet-backend/references/data-access.md)), `CancellationToken` everywhere
   - [ ] integration rows of the scenario table ([integration-tests.md](../dotnet-testing/references/integration-tests.md)); event handler, subscriber or job: [messaging.md](../dotnet-backend/references/messaging.md), [jobs.md](../dotnet-backend/references/jobs.md)
6. **Verify**: `dotnet build` (0 warnings) and `dotnet test -p:ModeratoSlowTests=true`; only then run `/moderato-engineering:review`.
