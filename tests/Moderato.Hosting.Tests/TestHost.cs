using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Endpoints;
using Moderato.Modularity;

namespace Moderato.Hosting.Tests;

/// <summary>
/// A host on a <see cref="TestServer"/> as the template writes it: <c>AddModeratoDefaults</c>, the capabilities,
/// <c>UseModerato</c>.
/// </summary>
internal static class TestHost
{
    public static readonly string[] Cultures = ["en", "nl"];

    public static async Task<WebApplication> StartAsync(
        Action<WebApplicationBuilder> capabilities,
        Action<WebApplication>? beforeAuthentication = null,
        IReadOnlyDictionary<string, string?>? settings = null,
        Action<RateLimitsBuilder>? limits = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Testing" });
        builder.WebHost.UseTestServer();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Moderato:MultiTenancy:Tenants:0:Id"] = TestTenants.Acme,
            ["Moderato:MultiTenancy:Tenants:0:Slug"] = "acme",
            ["Moderato:MultiTenancy:Tenants:0:Name"] = "Acme",
        });
        if (settings is not null)
            builder.Configuration.AddInMemoryCollection(settings);
        builder.AddModeratoDefaults(Cultures);
        builder.AddModeratoRateLimits(limits ?? (choice => choice.CountPerServer()));
        capabilities(builder);
        builder.Services.AddOpenApi("v1");
        builder.AddModule<ShopModule>();

        var app = builder.Build();
        app.UseModerato(beforeAuthentication);
        await app.StartAsync(TestContext.Current.CancellationToken);
        return app;
    }

    public static HttpClient Client(this WebApplication app, string? userId = null, string? tenantId = null)
    {
        var client = app.GetTestClient();
        if (userId is not null)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.UserId, userId);
        if (tenantId is not null)
            client.DefaultRequestHeaders.Add(TestAuthenticationHeaders.TenantId, tenantId);
        return client;
    }

    public static Endpoint Endpoint(this WebApplication app, string name) =>
        app.Services.GetRequiredService<EndpointDataSource>().Endpoints.Single(
            endpoint => endpoint.Metadata.GetMetadata<IEndpointNameMetadata>()?.EndpointName == name);
}

#pragma warning disable CA1812 // Instantiated by AddModule.
internal sealed class ShopModule : IModule, IModuleWithEndpoints
{
    public string Name => "shop";

    public void Install(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        app.MapGet(
            "/culture",
            () => TypedResults.Ok(Thread.CurrentThread.CurrentUICulture.Name)).WithName("Culture").AllowAnonymous();
        app.MapGet(
            "/me",
            (HttpContext context) => TypedResults.Ok(
                context.User.Identity?.Name)).WithName("Me").RequireAuthorization();
    }
}
#pragma warning restore CA1812
