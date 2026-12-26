using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.MultiTenancy.AspNetCore.Tests;

/// <summary>
/// A tiny minimal API on a <see cref="TestServer"/> with the documented order: authentication, current user, tenant
/// resolution, authorization, endpoints. Tenants <c>acme</c> and <c>globex</c>; test sign-in by header.
/// </summary>
internal sealed class TestApp : IAsyncDisposable
{
    public const string Suspended = "0193f000-0000-7000-8000-0000000000ff";

    public const string FormerAcme = "acme-old";

    private readonly WebApplication _app;

    private TestApp(WebApplication app) => _app = app;

    public static async Task<TestApp> StartAsync(
        Action<WebApplication> map,
        Action<IServiceCollection>? services = null,
        Action<TestAuthenticationOptions>? authentication = null,
        Action<TenantResolutionBuilder>? tenants = null)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Services.AddProblemDetails();
        builder.Services.AddModeratoTestAuthentication(authentication);
        builder.Services.AddAuthorization();
        builder.Services.AddSingleton<ITenantCatalog>(new TwoTenants());
        builder.Services.AddModeratoCurrentUser();
        builder.Services.AddModeratoTenantResolution(tenants ?? (chosen => chosen.UseClaim()));
        services?.Invoke(builder.Services);

        var app = builder.Build();
        app.UseModeratoTenantAddress();
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        app.UseModeratoTenantResolution();
        app.UseAuthorization();
        map(app);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new TestApp(app);
    }

    public HttpClient CreateClient(string? userId = "user-1", string? tenantId = TestTenants.Acme)
    {
        var client = _app.GetTestClient();
        if (userId is not null)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, userId);
        if (tenantId is not null)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, tenantId);
        return client;
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    private sealed class TwoTenants : ITenantCatalog
    {
        private static readonly TenantInfo[] Tenants = [
            new(TenantId.Parse(TestTenants.Acme, null), TenantSlug.From("acme"), "Acme"),
            new(TenantId.Parse(TestTenants.Globex, null), TenantSlug.From("globex"), "Globex"),
            new(TenantId.Parse(Suspended, null), TenantSlug.From("suspended"), "Suspended")
            {
                Status = TenantStatus.Suspended,
            }
        ];

        public Task<IReadOnlyList<TenantInfo>> GetAllAsync(CancellationToken cancellationToken) =>
            Task.FromResult<IReadOnlyList<TenantInfo>>(Tenants);

        public Task<TenantInfo?> FindAsync(TenantId tenantId, CancellationToken cancellationToken) =>
            Task.FromResult(Tenants.FirstOrDefault(tenant => tenant.Id == tenantId));

        // Acme was called acme-old.
        public Task<TenantInfo?> FindBySlugAsync(TenantSlug slug, CancellationToken cancellationToken) =>
            Task.FromResult(
                Tenants.FirstOrDefault(
                    tenant => tenant.Slug == slug || (slug.Value == FormerAcme && tenant == Tenants[0])));
    }
}
