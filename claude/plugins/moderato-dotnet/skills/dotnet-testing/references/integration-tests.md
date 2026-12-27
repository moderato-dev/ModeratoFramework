# Integration tests

## Fixture (`tests/Banking/src/Banking/Banking.IntegrationTests/Fixtures/BankingApi.cs`): the module alone, no app
- `[assembly: AssemblyFixture(typeof(TestSqlServer))]` once; `public sealed class <M>Api(TestSqlServer sql) : ModuleFixture<<M>Module>(sql)` per module (`ModuleHostBuilder`: just `AddModule<T>()` plus the framework defaults on an in-memory test server; no `<App>.Host`, no app reference); test classes use `IClassFixture<<M>Api>`: one database per class, created and migrated before the first test, dropped after.
- Migrate only the module: `MigrateAsync(cs, ct)` runs the module's own `<M>Migrations.MigrateUp(cs)` (`<M>.Database.Migrations`); `OtherConnectionStringNames` only for names the module reads besides its own. Never EF `EnsureCreated`. The app's Migrator and its settings are tested in `<App>.FlowTests` and the convention tests (the framework repo covers the Migrator run and audit storage through the app template's FlowTests and Ticketing; Banking has no FlowTests).
- One schema-vs-model test per DbContext: `await SchemaAssert.MatchesModelAsync<<M>DbContext>(api.Services)` (migrations and EF mapping agree; the module template generates it).
- `ConfigureHost(ModuleHostBuilder)`: `WithTenants(<tenant ids, GUIDs>)` (single-tenant app: `WithoutMultiTenancy()`), `WithSetting`, fakes for external ports (`ReplaceService<T>`, `ConfigureServices`). The host already runs in environment `Testing` with the relay and the job worker off.
- Tests run relay and jobs themselves, all on the fixture: `await api.RelayAsync(ct)`; `await api.Jobs.AdvanceAsync(span, api.Time.Advance, ct)` (`Recurring`, `Dead`); `api.Services`; the outbox: `await api.Database.ReadOutboxAsync("<schema>", type, ct)` **before** `RelayAsync` (the relay deletes what it sends). Audit: assert the audit event in the module outbox (the audit module is not installed; its storage is tested in `<App>.FlowTests`; Banking has none, the framework repo covers it in the app template and Ticketing). Events of another module come in with `api.Host.DeliverAsync(event, tenant, ct)` (single-tenant: without `tenant`) (inbox and tenant included); the publisher is not installed.
- Outbound HTTP is refused at once unless stubbed (non-loopback host: `InvalidOperationException` naming the client; ADR-0029). The stub lives in the fixture of the module that owns the integration, and in `<App>.FlowTests`.
- A query of another module is faked in the tests of the module that asks it: `builder.ReplaceService<IQueryHandler<GetPayableOrderQuery, Result<PayableOrder, OrderErrors.NotFound>>>(new ScriptedPayableOrders(...))` in `ConfigureHost`; the flow tests use the real one.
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
    IAccountRepository inner,
    IServiceScopeFactory scopes,
    ITenantContext tenant,
    ConcurrentWrites writes
) : IAccountRepository
{
    // … GetAsync and CountOpenAsync forward to inner

    public async Task<Result<ConcurrencyConflictError>> SaveAsync(Account account, CancellationToken cancellationToken)
    {
        if (writes.TryTake(account.Id))
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant.TenantId!.Value);
            var other = scope.ServiceProvider.GetRequiredService<IAccountRepository>();
            var concurrent = await other.GetAsync(account.Id, cancellationToken) ?? throw new InvalidOperationException(
                "No account to change.");
            concurrent.Deposit(Amount.Create(0.01m).AssertSuccess()).AssertSuccess();
            (await other.SaveAsync(concurrent, cancellationToken)).AssertSuccess();
        }

        return await inner.SaveAsync(account, cancellationToken);
    }
}

// Banking.IntegrationTests/Fixtures/BankingApi.cs — tenants, fakes for outbound ports; the host already has the relay and the jobs worker off (the tests run them).
protected override void ConfigureHost(ModuleHostBuilder builder) => builder
    .WithTenants(Acme, Globex)
    .WithCultures("en", "nl")
    .WithMcp() // the tools on /mcp, as the host maps them; only in an app with MCP
    .WithSetting(
        ConfigurationPath.Combine(
            ModeratoHttpClientOptions.SectionName,
            SanctionsScreeningClient.ClientName,
            nameof(ModeratoHttpClientOptions.BaseAddress)),
        "https://sanctions.example.com/v1/")
    .ConfigureServices(services =>
    {
        services.AddModeratoUnitResolution(units => units // as the host; only in an app with units
            .UsePath<Branch>("/r/{region}/b/{branch}")
            .ListWith<Region>(BankingPermissions.BoxesRead)
            .ListWith<Branch>(BankingPermissions.BoxesRead));
        services.AddHttpClient(SanctionsScreeningClient.ClientName).ConfigurePrimaryHttpMessageHandler(
            () => Sanctions);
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
A subscriber's target (a handler another module calls through the relay) is tested by calling it in a tenant scope, without the subscription: `using var scope = api.Services.CreateScope(); scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(TenantId.Parse(BankingApi.Acme, null)); var outcome = await scope.ServiceProvider.GetRequiredService<RecordPaymentHandler>().HandleAsync(message, ct); Assert.Equal(MessageOutcome.Handled, outcome);` (`MessageOutcome` is a must-use result: assert it).

## Flow tests across modules: `tests/<App>.FlowTests` (generated by the app template)
- A flow that touches two modules (order paid → payment → refund) lives in `<App>.FlowTests`, not in a module's IntegrationTests. One fixture (`<App>Api`, whole host), stubs for every outbound integration, one class per flow named after what the user achieves.
- Production adapters (opt-in, `[Trait("Category", "servicebus")]`, `-p:ModeratoServiceBusTests=true`, `MODERATO_TEST_SERVICEBUS` = the emulator's connection string): derive the fixture, set `ConnectionStrings:servicebus` and `Moderato:Messaging:AzureServiceBus:ConnectionStringName=servicebus`, and replace the host's Testing adapters in code: `factory.ConfigureServices(s => s.ReplaceModeratoMessagingTransport(m => m.UseAzureServiceBus()).ReplaceModeratoJobsAdapter(j => j.UseHangfire("Jobs", fallbackName: "Default")))`. The Migrator installs Hangfire's schema whenever the app references Hangfire. The processors and workers run for real: loop `RelayAsync` + `Time.Advance(1s)` + a short real delay until the state holds (Hangfire polls on the fake clock). Classes sharing one emulator must not run in parallel (`[Collection]` with `DisableParallelization`): every host consumes every subscription. Provision the emulator from `compose/servicebus-emulator.json` (a convention test keeps it equal to the registered topology).

## Rules
- Tests in a class share the database and do not depend on order: unique data per test (`TestData.CreateFaker`); a test asserting whole tables calls `Database.ResetAsync()` first.
- Key flows also get a load test before release.
- Helpers: [Moderato.Testing.Integration](../../packages/references/Moderato.Testing.Integration.md).
