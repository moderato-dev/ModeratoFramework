# Integration tests

## Fixture (`tests/Banking/tests/Banking.IntegrationTests/Fixtures/BankingApi.cs`)
- `[assembly: AssemblyFixture(typeof(TestSqlServer))]` once; `public sealed class <M>Api(TestSqlServer sql) : ApiFixture<Program>(sql)` per app; test classes use `IClassFixture<<M>Api>`: one database per class, created and migrated before the first test, dropped after.
- `MigrateAsync` runs the app's own migrations once per test database: call the host's `DatabaseMigrations.RunAsync(configuration, ct)` (the `migrate` command, so the deploy step is tested too). Never EF `EnsureCreated`.
- `ConfigureFactory`: `.WithSetting("environment", "Testing")`, connection strings for every database (audit), `Moderato:Messaging:Relay:IsEnabled=false`, `Host:IsJobsWorkerEnabled=false`, fakes for external ports (`ConfigureServices`, e.g. the HTTP handler behind a real adapter).
- Tests run relay and jobs themselves: `await api.RelayAsync(ct)`; `await api.Jobs.AdvanceAsync(span, api.Time.Advance, ct)`.
- Concurrency rows are deterministic: decorate the repository with an interleaving repository that saves a concurrent change between the use case's load and save (`ConcurrentWrites.Before(id)`); never parallel requests.
- Clients: `CreateClientAs(user => user.WithId(..).InTenant(..).WithPermissions(..))`; a test user per tenant. No Keycloak (test authentication scheme; it throws in Production).

## Scenarios (every row that applies to the use case)
|Scenario|Expect|
|-|-|
|Happy path|200/201/204, `Location` on create|
|Validation|400, `errors` per field|
|Business rule|422, `code`, `parameters`, translated `detail` (`Accept-Language: nl`)|
|Not found / other tenant|404|
|Concurrency|Interleaved save: 409; stale `If-Match` 412, missing 428|
|Idempotency|Same key twice: same response, one effect|
|ETag|`If-None-Match` current → 304; HEAD without body|
|Authorization|No permission → 403, no user → 401 (404 if existence sensitive)|
|Outbox|Event in the outbox with tenant, trace, audit scope|
|Audit|Scope with field changes; personal values excluded|
|Subscriber, job|Relay/advance by hand: effect once; duplicate delivery `Duplicate`; unknown aggregate rejected|
|Leakage|Failing dependency → generic 500 + `traceId`, no details|

## Rules
- Tests in a class share the database and do not depend on order: unique data per test (`TestData.CreateFaker`); a test asserting whole tables calls `Database.ResetAsync()` first.
- Key flows also get a load test before release.
- Helpers: [Moderato.Testing.Integration](../../packages/references/Moderato.Testing.Integration.md).
