# Integration tests

## Fixture (`tests/Banking/tests/Banking.IntegrationTests/Fixtures/BankingApi.cs`)
- `[assembly: AssemblyFixture(typeof(TestSqlServer))]` once; `public sealed class <M>Api(TestSqlServer sql) : ApiFixture<Program>(sql)` per app; test classes use `IClassFixture<<M>Api>`: one database per class, created and migrated before the first test, dropped after.
- Migrate every module the host installs (the host boots them all: a missing table of another module kills its jobs and subscribers): `OtherConnectionStringNames => [HostSettings.DefaultConnectionStringName, HostSettings.AuditConnectionStringName]` and `MigrateAsync(cs, ct) => DatabaseMigrations.RunAsync(MigrationConfiguration(cs), ct)` (the Migrator's own code: the test project references `<App>.Migrator`, so the deploy step is tested too). Never EF `EnsureCreated`.
- One schema-vs-model test per DbContext: `await SchemaAssert.MatchesModelAsync<<M>DbContext>(api.Services)` (migrations and EF mapping agree; the module template generates it).
- `ConfigureFactory`: `.WithSetting("environment", "Testing")`, `Moderato:Messaging:Relay:IsEnabled=false`, `Host:IsJobsWorkerEnabled=false`, fakes for external ports (`ReplaceService<T>`, `ConfigureServices`).
- Tests run relay and jobs themselves, all on `ApiFixture`: `await api.RelayAsync(ct)`; `await api.Jobs.AdvanceAsync(span, api.Time.Advance, ct)` (`Recurring`, `Dead`); `api.Services`; the outbox: `await api.Database.ReadOutboxAsync("<schema>", type, ct)` **before** `RelayAsync` (the relay deletes what it sends).
- Outbound HTTP is refused at once unless stubbed (non-loopback host: `InvalidOperationException` naming the client; ADR-0029). A module with an outbound integration is stubbed in **every** module fixture of the host: each boots the whole host.
- A port of another module (`IPayableOrders`) is faked in the tests of the module that reads it: `factory.ReplaceService<IPayableOrders>(new ScriptedPayableOrders(...))` in `ConfigureFactory`; the flow tests use the real one.
- Concurrency rows are deterministic and are **app fixture code** (they depend on the module's tables): decorate the repository so a save first lets "someone else" change and save the same aggregate in another scope, then run the use case; never parallel requests.
<!-- snippet: concurrent-writes banking-api-configure-factory -->
```csharp
// Banking.IntegrationTests/Fixtures/ConcurrentWrites.cs — app fixture code: the next save of a named account first saves a concurrent change in another scope; deterministic.
public sealed class ConcurrentWrites
{
    private readonly ConcurrentDictionary<AccountId, bool> _accounts = new();

    public void Before(AccountId accountId) => _accounts[accountId] = true;

    internal bool TryTake(AccountId accountId) => _accounts.TryRemove(accountId, out _);
}

internal sealed class InterleavingAccountRepository(
    IAccountRepository inner, IServiceScopeFactory scopes, ITenantContext tenant, ConcurrentWrites writes) : IAccountRepository
{
    // … GetAsync and CountOpenAsync forward to inner

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
    {
        if (writes.TryTake(account.Id))
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant.TenantId!.Value);
            var other = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
            var concurrent = await other.GetAsync(account.Id, cancellationToken) ?? throw new InvalidOperationException("No account to change.");
            concurrent.Deposit(Amount.Create(0.01m).AssertSuccess()).AssertSuccess();
            (await other.SaveAsync(concurrent, cancellationToken)).AssertSuccess();
        }

        return await inner.SaveAsync(account, cancellationToken);
    }
}

// Banking.IntegrationTests/Fixtures/BankingApi.cs — settings for tests, relay and jobs worker off (the tests run them), fakes for outbound ports.
protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) => factory
    .WithSetting("environment", "Testing")
    .WithSetting("Moderato:Messaging:Relay:IsEnabled", "false")
    .WithSetting(HostSettings.IsJobsWorkerEnabled, "false")
    .ConfigureServices(services =>
    {
        services.AddHttpClient(SanctionsScreeningClient.ClientName).ConfigurePrimaryHttpMessageHandler(() => Sanctions);
        services.AddSingleton(ConcurrentWrites);
        services.RemoveAll<IAccountRepository>();
        services.AddScoped<AccountRepository>();
        services.AddScoped<IAccountRepository>(provider => new InterleavingAccountRepository(
            provider.GetRequiredService<AccountRepository>(), provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<ITenantContext>(), ConcurrentWrites));
    });
```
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

## Handler-level tests
A subscriber's target (a handler another module calls through the relay) is tested by calling it in a tenant scope, without the subscription: `using var scope = api.Services.CreateScope(); scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set("acme"); var outcome = await scope.ServiceProvider.GetRequiredService<RecordPaymentHandler>().HandleAsync(message, ct); Assert.Equal(MessageOutcome.Handled, outcome);` (`MessageOutcome` is a must-use result: assert it).

## Flow tests across modules: `tests/<App>.FlowTests` (generated by the app template)
- A flow that touches two modules (order paid → payment → refund) lives in `<App>.FlowTests`, not in a module's IntegrationTests. One fixture (`<App>Api`, whole host), stubs for every outbound integration, one class per flow named after what the user achieves.
- Production adapters (opt-in, `[Trait("Category", "servicebus")]`, `-p:ModeratoServiceBusTests=true`, `MODERATO_TEST_SERVICEBUS` = the emulator's connection string): derive the fixture and set `Host:MessagingTransport=AzureServiceBus`, `ConnectionStrings:servicebus`, `Moderato:Messaging:AzureServiceBus:ConnectionStringName=servicebus`, `Host:JobsAdapter=Hangfire` plus `ConnectionStrings:Jobs`. `MigrationConfiguration(cs, settings)` gets `Host:JobsAdapter` too, so the Migrator's code installs Hangfire's schema. The processors and workers run for real: loop `RelayAsync` + `Time.Advance(1s)` + a short real delay until the state holds (Hangfire polls on the fake clock). Classes sharing one emulator must not run in parallel (`[Collection]` with `DisableParallelization`): every host consumes every subscription. Provision the emulator from `compose/servicebus-emulator.json` (a convention test keeps it equal to the registered topology).

## Rules
- Tests in a class share the database and do not depend on order: unique data per test (`TestData.CreateFaker`); a test asserting whole tables calls `Database.ResetAsync()` first.
- Key flows also get a load test before release.
- Helpers: [Moderato.Testing.Integration](../../packages/references/Moderato.Testing.Integration.md).
