---
name: dotnet-testing
description: Applies Moderato testing conventions to .NET - test-driven development, xUnit domain tests, functional builders, Testcontainers integration tests, Bogus data, convention tests. Use when writing or reviewing .NET tests or implementing backend behaviour.
paths:
  - "**/*Tests/**/*.cs"
  - "**/*Tests.csproj"
---

# Moderato .NET testing

## TDD loop
1. One test for the next behaviour → run → **must fail**.
2. Minimal code → run → passes.
3. Refactor → run → next test.

## Unit tests
- xUnit, domain first. `FakeTimeProvider`; data passed in.
- Names describe behaviour; class + method read as a spec: `OpeningAnAccount.A_customer_at_the_limit_cannot_open_another_account`.
- xUnit `Assert` + own extensions; no FluentAssertions. No domain mocks; fakes for ports.

## Builders
- One per aggregate; default build is valid; nested/required values auto-filled.
- Functional methods setting several fields: `AsNewCustomer()`, `AtAccountLimit()`. `WithX()` only for one specific value.

## Integration tests
- `<M>.IntegrationTests` per module; `WebApplicationFactory` + Testcontainers; Bogus fixed seed; no order dependency.
- Scenario table: [integration-tests.md](references/integration-tests.md).
- Verify.NET only sparingly (fits TDD poorly).

## Convention tests
Rules enforced as tests: [convention-tests.md](references/convention-tests.md). Example code: `dotnet-backend` skill, `references/example-tests.md`.
