using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Moderato.Modularity;
using Moderato.Testing.Integration;

namespace Moderato.AspNetCore.Endpoints.Tests.Fixtures;

/// <summary>The host as the template writes it: modules added explicitly, endpoints mapped per module.</summary>
public static class BankingApi
{
    public static async Task<WebApplication> StartAsync(
        Action<IServiceCollection>? services = null,
        Action<WebApplication>? map = null,
        Dictionary<string, string?>? settings = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(settings ?? []);
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddModeratoEndpoints();
        builder.Services.AddModeratoTestAuthentication();
        services?.Invoke(builder.Services);
        builder.AddModule<BankingModule>().AddModule<CustomerCareModule>().AddModule<ReportingModule>()
            .AddModule<PlatformModule>();

        var app = builder.Build();
        app.UseAuthentication();
        app.UseAuthorization();
        app.MapModules();
        map?.Invoke(app);

        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    public static HttpClient ClientWith(this WebApplication app, params string[] permissions)
    {
        var client = app.GetTestClient();
        client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, "u1");
        if (permissions.Length > 0)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.Permissions, string.Join(',', permissions));
        return client;
    }
}
