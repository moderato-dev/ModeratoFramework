using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.ProblemDetails;
using Moderato.Jobs.Abstractions;
using Moderato.Messaging;
using Moderato.Messaging.Abstractions;
using Moderato.Messaging.InProcess;
using Moderato.Modules.Audit;
using Moderato.Modules.Platform.Contracts;
using Moderato.Modules.Platform.Infrastructure.Database;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Testing.Integration;

namespace Moderato.Modules.Platform.Tests.Fixtures;

public sealed class PlatformApp : IAsyncDisposable
{
    private readonly WebApplication _app;

    private PlatformApp(WebApplication app, FakeDeadLetters deadLetters)
    {
        _app = app;
        DeadLetters = deadLetters;
    }

    public FakeDeadLetters DeadLetters { get; }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static async Task<PlatformApp> StartAsync(string connectionString)
    {
        var builder = WebApplication.CreateSlimBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Services.AddModeratoProblemDetails();
        builder.Services.AddModeratoTestAuthentication();
        builder.Services.AddAuthorization();
        builder.Services.AddModeratoCurrentUser();
        builder.Configuration.AddInMemoryCollection(
            new Dictionary<string, string?>
            {
                ["Moderato:MultiTenancy:Tenants:0:Id"] = "0193f000-0000-7000-8000-00000000000a",
                ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
                ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
            });
        builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        builder.Services.AddModeratoEndpoints();
        var deadLetters = new FakeDeadLetters();
        builder.Services.AddSingleton<IDeadLetters>(deadLetters);
        builder.Services.AddSingleton<IDeadJobs, FakeDeadJobs>();
        builder.AddPlatformModule(platform => platform.UseSqlServer(connectionString));
        builder.AddAuditModule(audit => audit.AuditedModules(PlatformModule.ModuleName).UseSqlServer(connectionString));
        builder.AddModeratoMessaging(m => m.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));

        var app = builder.Build();
        app.UseModeratoProblemDetails();
        app.UseAuthentication();
        app.UseModeratoCurrentUser();
        app.UseModeratoTenantResolution();
        app.UseAuthorization();
        app.MapModules();
        await app.StartAsync(Token);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            // One database for the class: every test starts with an empty audit.
            await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database.ExecuteSqlRawAsync(
                "DELETE FROM [audit].[AuditRecords]; DELETE FROM [platform].[OutboxMessages];",
                Token);
        }

        return new PlatformApp(app, deadLetters);
    }

    public IServiceProvider Services => _app.Services;

    public HttpClient CreateClient(params string[] permissions)
    {
        var client = _app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, "operator-1");
        client.DefaultRequestHeaders.Add(
            TestAuthenticationHeaders.Permissions,
            string.Join(',', permissions.Length > 0 ? permissions : PlatformPermissions.All));
        return client;
    }

    public static Uri Url(string path) => new($"/api/moderato/platform{path}", UriKind.Relative);

    public async Task<HttpResponseMessage> QueryAsync(string path, object body, params string[] permissions)
    {
        using var client = CreateClient(permissions);
        using var request = new HttpRequestMessage(HttpMethod.Parse("QUERY"), Url(path))
        {
            Content = JsonContent.Create(body),
        };
        return await client.SendAsync(request, Token);
    }

    public async Task<HttpResponseMessage> PostAsync(string path, object body, params string[] permissions)
    {
        using var client = CreateClient(permissions);
        return await client.PostAsJsonAsync(Url(path), body, Token);
    }

    public async Task<IReadOnlyList<AuditedAction>> AuditAsync()
    {
        await Services.GetRequiredService<OutboxRelay>().RelayOnceAsync(Token);
        await using var scope = Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<PlatformDbContext>().Database
            .SqlQuery<AuditedAction>($"""
                SELECT [ScopeKey], [EntityId], [UserId] FROM [audit].[AuditRecords]
                WHERE [EntityType] = 'dead-letter'
                ORDER BY [OccurredAt], [Sequence]
                OFFSET 0 ROWS
                """)
            .ToListAsync(Token);
    }

    public ValueTask DisposeAsync() => _app.DisposeAsync();
}

public sealed record AuditedAction(string ScopeKey, string EntityId, string? UserId);
