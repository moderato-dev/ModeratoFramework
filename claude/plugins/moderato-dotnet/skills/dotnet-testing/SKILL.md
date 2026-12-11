---
name: dotnet-testing
description: Applies Moderato testing conventions to .NET - test-driven development, xUnit v3 domain tests, stored-aggregate factories, SQL Server integration tests with a test sign-in, flow tests, convention tests. Use when writing or reviewing .NET tests or implementing backend behaviour.
paths:
  - "**/*Tests/**/*.cs"
  - "**/*Tests.csproj"
---

# Moderato .NET testing

Reference: `tests/Banking/tests`; examples in [example-tests.md](../dotnet-backend/references/example-tests.md).

## TDD loop
1. One test for the next behaviour → run → **must fail**.
2. Minimal code → run → passes.
3. Refactor → run → next test.

## Unit tests (`<M>.Domain.Tests`)
- xUnit v3 (`OutputType` Exe + `IsTestProject`), domain first. `FakeTimeProvider`; data passed in. No SQL, no host.
- Names describe behaviour; class + method read as a spec: `OpeningAnAccount.A_blocked_customer_cannot_open_an_account`.
- `Moderato.Testing`: `AssertSuccess()`, `AssertFailure().Is<TError>()`, `AssertRaised<TEvent>()`, `AssertNoEventsRaised()`. xUnit `Assert`; no FluentAssertions. No domain mocks; fakes for ports.
- Build aggregates with `FromStorage` factories (`StoredCustomers.Active()`) or a builder with functional methods (`AtAccountLimit()`); default valid; `WithX()` only for one specific value.

## Integration tests (`<M>.IntegrationTests`)
- `ApiFixture<Program>` per test class: own migrated database, host in environment `Testing` (production rules), test sign-in (`Teller()`, `Client(tenant, user, permissions)`), fake clock, relay and job worker off (tests run them).
- SQL Server: `MODERATO_TEST_SQL` → Testcontainers → fail. `[Trait("Category", "slow")]` on every class; run with `dotnet test -p:ModeratoSlowTests=true`.
- Scenario table and fixture rules: [integration-tests.md](references/integration-tests.md). Bogus with a fixed seed; no order dependency.
- Verify.NET only sparingly (fits TDD poorly).

## Convention tests (`<App>.ConventionTests`)
Rules enforced as tests, fast (placeholder connection strings): [convention-tests.md](references/convention-tests.md).
