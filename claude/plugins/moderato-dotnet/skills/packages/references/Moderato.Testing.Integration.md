# Moderato.Testing.Integration

Fixtures for module integration tests (`<M>.IntegrationTests`): SQL Server resolved per ADR-0017, a database per test class, the app in memory on fake time with a test sign-in, assertions for the HTTP conventions, and a fake OpenID Connect provider.

## Install
1. `<PackageReference Include="Moderato.Testing.Integration" />` in the `<M>.IntegrationTests` project (xUnit v3).
2. Once per test assembly: `[assembly: AssemblyFixture(typeof(TestSqlServer))]`.
3. One fixture per app: derive from `ApiFixture<Program>` (or `DatabaseFixture` without a host); no app: [the module host](Moderato.Testing.Integration.ModuleHost.md) (`ModuleHostBuilder`, `ModuleFixture<TModule>`, `DeliverAsync`). An app with a [secret setting](../../dotnet-backend/references/settings-secrets.md): `factory.ReplaceService<ISecretStore>(new InMemorySecretStore())` in its fixture (a module host has it).

## Use
```csharp
// The module's fixture: connection string name, migrations (any tool), fakes for ports
public sealed class TestAppApi(
    TestSqlServer sqlServer
) : ApiFixture<Program>(sqlServer)
{
    protected override string ConnectionStringName => TestAppSettings.ConnectionStringName;

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        TestMigrations.RunAsync(connectionString, cancellationToken);   // e.g. the module's FluentMigrator runner

    protected override void ConfigureFactory(ModeratoWebApplicationFactory<Program> factory) =>
        factory.ReplaceService<IGreeter>(new FakeGreeter(FakeGreeting));
}

// A test class: its own database, created and migrated before the first test, dropped after the last
public sealed class HostingTheAppOnItsOwnDatabase(
    TestAppApi api
) : IClassFixture<TestAppApi>
{
    [Fact]
    public async Task Clients_sign_in_as_test_users()
    {
        using var client = api.CreateClientAs(user => user.WithId("u1").InTenant(Acme).WithPermissions(TestAppSettings.ReadAccounts));

        using var response = await client.SendAsync(HttpMethod.Get, "/accounts");

        await response.AssertStatusAsync(HttpStatusCode.OK);
    }
}

// Scenario table helpers
var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "accounts.max-reached");
Assert.Equal(5, problem.GetParameter<int>("maximum"));
var etag = first.AssertETag();
using var second = await client.SendAsync(HttpMethod.Get, "/items/1", configure: request => request.WithIfNoneMatch(etag));   // 304
using var response = await _client.QueryAsJsonAsync(new Uri("/customers", UriKind.Relative), new CustomerQuery { Page = 2, PageSize = 2 }, Cancellation);
var page = await response.ReadPageAsync<string>(Cancellation);   // Items, Page, PageSize, TotalItems, TotalPages
```

## SQL Server (ADR-0017)
|Order|Source|When|
|-|-|-|
|1|`MODERATO_TEST_SQL`|Set and not blank: a server-level connection string (in-image SQL Server, sidecar, host). Docker is not probed|
|2|Testcontainers, `mcr.microsoft.com/mssql/server:2025-latest`|A Docker daemon answers: one container per test run (memory capped at 2 GiB, started up to 3 times when it exits at start), removed at the end|
|3|Failure|Neither: every test fails with how to fix it (`eval "$(bash scripts/dev/start-sql.sh)"`, the variable, Docker). Never skipped|

`TestSqlServer.Source` says which one was used; a malformed variable fails naming it.

## Databases
- `moderato_test_<TestClass>_<12 hex>` (≤ 128 characters), one per test class fixture, never shared between classes.
- Dropped when the fixture is disposed, open sessions included (the app's pool too).
- Leftovers of crashed runs: the first database of a run drops `moderato_test_*` databases older than `TestDatabase.StaleAfter` (best effort).
- A failing migration drops the database and fails the fixture with the migration's exception.

### Tests within a class
- Tests share the class's database and must not depend on order: each test creates the rows it needs, with unique values from `TestData.CreateFaker(nameof(ThisTest))`.
- A test that asserts on whole tables (counts, lists) first calls `Database.ResetAsync(keepTables: ["dbo.Countries"])`: deletes every row (constraints off, re-checked after), keeps the schema and reference data seeded by migrations.
- Why delete rows and not recreate: `CREATE` + `DROP DATABASE` is 0.6–0.75 s plus the migrations per test; Respawn would be a new package for the same `DELETE`s.

## Test sign-in
`ModeratoWebApplicationFactory` calls `services.AddModeratoTestAuthentication()`: the test scheme becomes the default (authenticate, challenge, forbid), overriding JWT bearer or cookies. It throws in the `Production` environment and exists only in this package.

|`TestUser`|Header|Claim (`TestAuthenticationOptions`)|
|-|-|-|
|`WithId("u1")`, default `test-user`|`Moderato-Test-User-Id`|`ClaimTypes.NameIdentifier`, also the name|
|`InTenant("<tenant id, a GUID>")`|`Moderato-Test-Tenant-Id`|`tenant_id`; names the tenant next to the resolvers of the app, so test URLs have none|
|`WithPermissions("accounts.open")`|`Moderato-Test-Permissions`|`permission`, one per value (permission = policy name)|
|`WithRoles("teller")`|`Moderato-Test-Roles`|`ClaimTypes.Role`, so `IsInRole` works|

- No user header = anonymous: `CreateAnonymousClient()` gets 401 on protected endpoints.
- Values with commas, control characters or surrounding spaces are rejected (`ArgumentException`).
- Policies that name their own authentication scheme keep it: name none, use the default.

## Fake OpenID Connect provider (ADR-0036)
`FakeOidcProvider`: discovery, JWKS, code flow with PKCE (S256 only), logout; RS256 ID tokens with a key made at start. Checks client, secret, exact redirect URIs and the PKCE verifier; codes are single-use. No passwords: anyone picks any user, so `AddFakeOidcProvider` refuses any environment but `Development`/`Testing`.
```csharp
// Its own process (tools/FakeOidc: local runs, E2E-fast); section FakeOidc
builder.AddFakeOidcProvider();   // on WebApplication.CreateSlimBuilder(args)
app.MapFakeOidcProvider();       // GET /authorize: a button per user (data-testid="sign-in-<id>"), POST: form post to the app
// In-process (BFF tests): back channel + the browser's part as a method
oidc.BackchannelHttpHandler = provider.CreateBackchannelHandler();
var authorization = provider.Authorize(loginRedirect, new FakeOidcUser("u-1", "Jan") { Tenant = "acme", TenantId = acmeId, Roles = ["teller"] });
```

|`FakeOidc:`|Meaning|
|-|-|
|`Issuer`|Default `http://localhost:5290`; endpoints under its path (`/authorize`, `/token`, `/jwks`, `/logout`)|
|`ClientId`, `ClientSecret`|The one client (`client_secret_post`); no secret: public client|
|`RedirectUris`, `PostLogoutRedirectUris`|Exact matches, or `https://*.localhost:7180/...` for a subdomain per tenant; others are refused (400)|
|`PersonasPath`|`personas.json`: `[{ "id", "name", "tenant", "tenantId", "roles": [], "email" }]`; `id` → `sub`, `tenantId` → the tenant claim, `tenant` = the slug on the button|
|`RoleClaimType`, `TenantClaimType`|Default `roles`, `tenant_id`; a dotted path nests (`realm_access.roles`)|

## Host
|`ModeratoWebApplicationFactory<TEntryPoint>`|Meaning|
|-|-|
|`WithConnectionString(name, value)`, `WithSetting(key, value)`|Overrides configuration before `Program` reads it. Set already: a new password pepper per run (`Moderato:Identity:Passwords:Peppers:v1`)|
|`Time`|`FakeTimeProvider` replacing `TimeProvider`; shared by a class's tests, so `SetUtcNow` in each test that needs it|
|`ReplaceService<T>(fake)`, `ConfigureServices(...)`|Fakes for ports, after the app's registrations|
|`RelayAsync(ct)`|One relay pass (`OutboxRelay.RelayOnceAsync`): every module's outbox to its subscribers; returns the count. Run with `Moderato:Messaging:Relay:IsEnabled` = `false`. No messaging → `InvalidOperationException`|
|`Jobs`|The in-memory job adapter (`InMemoryJobs`): `Jobs.AdvanceAsync(duration, Time.Advance, ct)`, `Scheduled`, `Recurring`, `Dead`. Another adapter → `InvalidOperationException` naming `UseInMemory`|
|Outbound HTTP (`IHttpClientFactory` clients)|Still on the real network handler: loopback hosts go through, any other host throws `InvalidOperationException` at once (no retry on the fake clock = no hang) naming the client and how to stub it (`AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(...)` or `ReplaceService`). Every fixture of the host needs the stub|
|`CreateClientAs(...)`, `CreateAnonymousClient()`|Clients (also on any `WebApplicationFactory<T>`)|

`ApiFixture<T>` forwards `Services`, `RelayAsync`, `Jobs`, `Time`, the client methods. `OtherConnectionStringNames` (default none): more connection string names that get the test database (the audit module's). Migrate every module the host installs through the app's Migrator steps (`<App>.Migrator`, referenced by the test project):
```csharp
protected override IReadOnlyCollection<string> OtherConnectionStringNames => [HostSettings.AuditConnectionStringName];
protected override Task MigrateAsync(string connectionString, CancellationToken ct) =>
    ModeratoMigrator.MigrateAsync(MigrationConfiguration(connectionString), DatabaseMigrations.Configure, ct);
```

Configure before the first client; afterwards `InvalidOperationException`. A test needing other services: `api.Factory.WithWebHostBuilder(...)` (separate app, same database).
Schema-vs-model test (ADR-0005): [Moderato.Testing.Integration.EntityFrameworkCore](Moderato.Testing.Integration.EntityFrameworkCore.md). Tools for AI clients: [Moderato.Testing.Integration.Mcp](Moderato.Testing.Integration.Mcp.md); an endpoint `Program` maps and the module does not: `ModuleHostBuilder.MapEndpoints(...)`.

## HTTP helpers
|Scenario|Helper|
|-|-|
|Any request, happy path|`client.SendAsync(method, route, body?, configure?)`: body as JSON (an `HttpContent` as it is, e.g. a JSON patch), `configure` adds headers, cancelled with the test; no own copy in the app. `AssertStatusAsync(status)` (failure shows the body), `AssertCreatedAsync()` → `Location`|
|Validation|`AssertValidationProblemAsync("Name")` → `Errors`|
|Business rule, conflict, 412, generic 500|`AssertProblemAsync(status, code?)`; `GetCode()`, `GetParameter<T>(name)`, `GetTraceId()`|
|ETag|`AssertETag()`, `WithIfNoneMatch(etag)`, `WithIfMatch(etag)`|
|Idempotency|`WithIdempotencyKey(key)` (quotes the key): send twice, compare|
|Search, paging|`QueryAsJsonAsync(uri, query)` (HTTP `QUERY`), `ReadPageAsync<T>()`; other options: `ReadPageAsync<T>(options)` (strongly typed values need none)|
|Outbox|`Database.ReadOutboxAsync(schema, type?, ct)` → `OutboxMessageRow(Type, Source, Headers, Body)` in publish order, plain SQL on `<schema>.OutboxMessages`; read before `RelayAsync` (the relay deletes what it sent)|

Audit trail and concurrency interleaving (a repository decorator that saves a concurrent change between load and save) stay in the app's fixture: they depend on the module's tables and aggregates.

## Configure
|Setting|Default|Meaning|
|-|-|-|
|`MODERATO_TEST_SQL`|—|Server-level connection string; wins over Docker|
|`TestAuthenticationOptions` claim types|see above|Match what the app's authorization and tenant resolution read|
|`TestDatabase.StaleAfter`|2 h|Age after which a `moderato_test_*` database counts as left over|
|`TestData.Seed`|`20261210`|Seed of every faker; a scope derives its own fixed seed|

## Rules
- [Testing skill](../../dotnet-testing/SKILL.md) · [Scenario table](../../dotnet-testing/references/integration-tests.md)
- [ADR-0017](../../../../../../docs/adr/0017-framework-devcontainer-and-local-dependencies.md): resolution order, test sign-in instead of Keycloak.
- [Platform: authorization](../../dotnet-backend/references/platform.md) (permission = policy).
