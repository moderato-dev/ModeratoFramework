# ADR-0029: Test fixtures refuse outbound HTTP unless stubbed

Proposed · testing · 2026-12-11

## Context
- A module fixture boots the whole host, so a new module with an outbound integration made every other module's tests call the real endpoint (`psp.example.com`). The failing call retried on a fake clock nobody advanced: the relay never returned, the test process sat at 0 % CPU.
- `Moderato.Testing.Integration` needs the outbox relay and the in-memory jobs (`RelayAsync`, `Jobs`), so it references `Moderato.Messaging` and `Moderato.Jobs.InMemory`.

## Decision
- `ModeratoWebApplicationFactory` keeps the real primary handler of every `IHttpClientFactory` client but wraps it: a request to a loopback host passes, any other host throws `InvalidOperationException` at once, naming the client and how to stub it (`ConfigurePrimaryHttpMessageHandler`, `ReplaceService`).
- Every fixture of a host stubs every outbound integration; the flow-test fixture too.
- `Moderato.Testing.Integration` depends on `Moderato.Messaging` and `Moderato.Jobs.InMemory` (relay and job helpers on `ApiFixture`); apps that test with other adapters still use these two for the test host's in-process runs.

## Rejected
|Alternative|Why|
|-|-|
|Fail on the retry timeout|Takes minutes on a fake clock, and hides the cause|
|Advance the fake clock in the relay|Hides a missing stub, hits the network when it is real time|
|Helpers in a separate package|Every integration-test project needs them; one more package for two dependencies|

## Consequences
- A forgotten stub is a red test with the fix in the message, not a hang.
- Tests that really need the network use a loopback server.
