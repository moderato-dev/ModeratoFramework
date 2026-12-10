---
name: new-feature
description: Scaffolds and implements a new backend use case (vertical slice) in a Moderato module, test-driven. Use when asked to add a feature, use case, endpoint or operation to a module.
argument-hint: "<Module> <UseCase> [Aggregate]"
---

# New use case

1. **Generate**: `dotnet new moderato-feature --module <Module> --name <UseCase> --aggregate <Aggregate>`.
   Template missing? Create the same files by hand from `${CLAUDE_PLUGIN_ROOT}/skills/dotnet-backend/references/example-application-api.md` and tell the user.
2. **Clarify**: list rules, errors and the one aggregate that changes. Ask if unclear.
3. **TDD**: per rule a failing domain test → code → green (builders, `FakeTimeProvider`).
4. **Complete**, as a checklist:
   - [ ] errors in the use case `union`, each mapped in the endpoint
   - [ ] data annotations + examples on contracts
   - [ ] translations for new error and audit keys, all languages
   - [ ] `.Audited(...)`, `RequireAuthorization(...)`, `.RequireIdempotencyKey()` (create)
   - [ ] paging for lists, `CancellationToken` everywhere
   - [ ] handler and endpoint registered in the module
   - [ ] integration tests (`dotnet-testing` scenario table)
5. **Verify**: `dotnet build` and `dotnet test` pass; only then run `/moderato-engineering:review`.
