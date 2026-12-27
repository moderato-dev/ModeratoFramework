using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using ModelContextProtocol.Client;
using Moderato.Modularity;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;
using Moderato.Units.Abstractions;
using Moderato.Units.AspNetCore;
using Moderato.Units.Primitives;

namespace Moderato.AspNetCore.Mcp.Tests;

// An app with the modules banking and support, the tenants acme and globex, and the workspaces core and labs. Its MCP
// client is the SDK's own.
internal sealed class TestApp : IAsyncDisposable
{
    public static readonly UnitId Core = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000001"));
    private static readonly UnitId Labs = UnitId.From(Guid.Parse("0193a000-0000-7000-8000-000000000002"));

    public static readonly UnitTree Units = new(
    [
        new UnitNode(typeof(Workspace), Core, null) { Slug = UnitSlug.From("core"), Name = "Core" },
        new UnitNode(typeof(Workspace), Labs, null) { Slug = UnitSlug.From("labs"), Name = "Labs" },
    ]);

    private readonly WebApplication _app;

    private TestApp(WebApplication app, RecordedCalls calls) => (_app, Calls) = (app, calls);

    public RecordedCalls Calls { get; }

    public IServiceProvider Services => _app.Services;

    public IReadOnlyList<Endpoint> Endpoints => _app.Services.GetRequiredService<EndpointDataSource>().Endpoints;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static async Task<TestApp> StartAsync(
        Action<WebApplication>? map = null,
        Action<WebApplicationBuilder>? arrange = null,
        Action<TenantResolutionBuilder>? tenants = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Services.AddProblemDetails();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddModeratoCurrentUser();
        builder.Services.AddSingleton<ITenantCatalog>(new TwoTenants());
        builder.Services.AddModeratoTenantResolution(tenants ?? (chosen => chosen.UseClaim()));
        builder.Services.AddSingleton<IUnitTree>(new TwoWorkspaces());
        builder.AddModeratoUnits(units => units.UsePath<Workspace>("/w/{workspace}"));
        builder.AddModule<BankingModule>();
        builder.AddModule<SupportModule>();
        var calls = new RecordedCalls();
        foreach (var module in new[] { "banking", "support", "orders", "watched", "refunds" })
            builder.Services.AddKeyedScoped(module, (scope, _) => calls.For(module, scope));
        builder.AddModeratoMcp();
        arrange?.Invoke(builder);

        var app = builder.Build();
        try
        {
            app.UseModeratoTenantAddress();
            app.UseModeratoUnitAddress();
            app.UseAuthentication();
            app.UseModeratoCurrentUser();
            app.UseModeratoTenantResolution();
            app.UseModeratoUnitResolution();
            app.UseAuthorization();
            (map ?? (all => all.MapModeratoMcp("/mcp", mcp => mcp.AddModules())))(app);
            await app.StartAsync(Cancel);
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }

        return new TestApp(app, calls);
    }

    public HttpClient CreateHttpClient(
        string? userId = "user-1",
        string tenantId = TestTenants.Acme,
        params string[] permissions)
    {
        var client = _app.GetTestClient();
        if (userId is null)
            return client;

        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, userId);
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, tenantId);
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.Permissions, string.Join(',', permissions));
        return client;
    }

    public Task<McpClient> ConnectAsync(params string[] permissions) =>
        ConnectAsync("http://localhost/mcp", permissions);

    public Task<McpClient> ConnectAsync(string address, string[] permissions, string tenantId = TestTenants.Acme) =>
        McpClient.CreateAsync(
            new HttpClientTransport(
                new HttpClientTransportOptions
                {
                    Endpoint = new Uri(address),
                    TransportMode = HttpTransportMode.StreamableHttp,
                },
                CreateHttpClient(tenantId: tenantId, permissions: permissions),
                ownsHttpClient: true),
            cancellationToken: Cancel);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private sealed class TwoTenants : ITenantCatalog
    {
        private static readonly TenantInfo[] Tenants =
        [
            new(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme"),
            new(TenantId.Parse(TestTenants.Globex, null), TenantSlug.From("globex"), "Globex"),
        ];

        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>(Tenants);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(Tenants.FirstOrDefault(tenant => tenant.Id == tenantId));

        public Task<TenantInfo?> FindBySlugAsync(TenantSlug slug, CancellationToken cancellationToken) =>
            Task.FromResult(Tenants.FirstOrDefault(tenant => tenant.Slug == slug));
    }

    private sealed class TwoWorkspaces : IUnitTree
    {
        public ValueTask<UnitTree> GetAsync(CancellationToken cancellationToken) => ValueTask.FromResult(Units);

        public UnitTree GetNow() => Units;

        public void Evict()
        {
        }
    }
}

public sealed class Workspace(
    UnitId id,
    UnitSlug slug,
    string name
) : Unit(id, slug, name);
