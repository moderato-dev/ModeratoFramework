using Moderato.Modules.Tenants.Infrastructure.Database;
using System.Net.Http.Headers;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ETags;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Auditing.Abstractions;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;
using Moderato.Modules.Audit;
using Moderato.Modules.Tenants.Contracts.Responses;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Infrastructure;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Tenants.Tests.Fixtures;

public sealed class TenantsApp : IAsyncDisposable
{
    private readonly WebApplication _app;

    private TenantsApp(WebApplication app, FakeTimeProvider time, RecordedSecurityEvents securityEvents)
    {
        _app = app;
        SecurityEvents = securityEvents;
        Time = time;
    }

    public FakeTimeProvider Time { get; }

    public RecordedSecurityEvents SecurityEvents { get; }

    public IServiceProvider Services => _app.Services;

    public ITenantCatalog Catalog => Services.GetRequiredService<ITenantCatalog>();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<TenantsApp> StartAsync(
        string connectionString,
        Action<TenantsModuleBuilder>? oldSlugs = null)
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 24, 9, 0, 0, TimeSpan.Zero));
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoETags();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();
        builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        var securityEvents = new RecordedSecurityEvents();
        builder.Services.AddSingleton<ISecurityEventRecorder>(securityEvents);
        builder.AddTenantsModule(tenants =>
        {
            tenants.UseSqlServer(connectionString).CreatedByPlatformAdmins().ReserveOldSlugs();
            oldSlugs?.Invoke(tenants);
        });
        builder.AddAuditModule(
            audit => audit.AuditedModules(TenantsModule.ModuleName).UseSqlServer(connectionString));
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        app.UseModeratoTenantResolution();
        app.UseAuthorization();
        app.MapModules();
        app.MapGet("/work", () => TypedResults.Ok("work")).RequireAuthorization();
        await app.StartAsync(Token);
        return new TenantsApp(app, time, securityEvents);
    }

    public HttpClient CreateClient(TenantId? tenantId = null, params string[] permissions)
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, "platform-admin");
        if (tenantId is { } id)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, id.ToString());
        client.DefaultRequestHeaders.Add(
            TestAuthenticationHeaders.Permissions,
            string.Join(',', permissions.Length > 0 ? permissions : TenantsPermissions.All));
        return client;
    }

    public static Uri Url(string path) => new($"/api/moderato/tenants{path}", UriKind.Relative);

    public static string NewSlug(string prefix = "t") => $"{prefix}-{Guid.NewGuid():n}"[..20];

    public async Task<TenantResponse> CreateTenantAsync(string slug)
    {
        using var client = CreateClient();
        using var response = await client.PostAsJsonAsync(Url(""), new { slug, name = $"Name of {slug}" }, Token);
        await response.AssertCreatedAsync();
        return (await response.Content.ReadFromJsonAsync<TenantResponse>(Token))!;
    }

    public async Task<HttpResponseMessage> RenameAsync(TenantResponse tenant, string slug, string name = "Renamed")
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Put, Url($"/{tenant.TenantId}"))
        {
            Content = JsonContent.Create(new { slug, name }),
        };
        request.Headers.IfMatch.Add(new EntityTagHeaderValue($"\"{tenant.Version}\""));
        return await client.SendAsync(request, Token);
    }

    public async Task<TenantResponse> RenamedAsync(TenantResponse tenant, string slug)
    {
        using var response = await RenameAsync(tenant, slug);
        await response.AssertStatusAsync(System.Net.HttpStatusCode.OK);
        return (await response.Content.ReadFromJsonAsync<TenantResponse>(Token))!;
    }

    public async Task<HttpResponseMessage> PostAsync(string path)
    {
        using var client = CreateClient();
        return await client.PostAsync(Url(path), content: null, Token);
    }

    public async Task<HttpResponseMessage> ReleaseAsync(string slug)
    {
        using var client = CreateClient();
        return await client.DeleteAsync(Url($"/slugs/{slug}"), Token);
    }

    public async Task<HttpResponseMessage> WorkInAsync(TenantId tenantId)
    {
        using var client = CreateClient(tenantId);
        return await client.GetAsync(new Uri("/work", UriKind.Relative), Token);
    }

    public Task<TenantInfo?> FindBySlugAsync(string slug) => Catalog.FindBySlugAsync(TenantSlug.From(slug), Token);

    public async Task<IReadOnlyList<AuditedAction>> AuditOfAsync(string entityType, string entityId)
    {
        await Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TenantsDbContext>().Database
            .SqlQuery<AuditedAction>($"""
                SELECT [ScopeKey], [Action], [UserId] FROM [audit].[AuditRecords]
                WHERE [EntityType] = {entityType} AND [EntityId] = {entityId} AND [TenantId] IS NULL
                ORDER BY [OccurredAt] DESC, [Sequence] DESC
                OFFSET 0 ROWS
                """)
            .ToListAsync(Token);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}

public sealed record AuditedAction(string ScopeKey, string Action, string? UserId);
