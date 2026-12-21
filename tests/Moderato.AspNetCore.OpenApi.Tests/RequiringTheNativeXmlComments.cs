using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.OpenApi.Tests;

/// <summary>
/// Descriptions and examples come from ASP.NET Core's own XML comment generator, which only works when the host calls
/// <c>AddOpenApi</c>.
/// </summary>
public sealed class RequiringTheNativeXmlComments
{
    [Fact]
    public async Task A_host_that_does_not_call_AddOpenApi_fails_at_start_up_naming_the_fix()
    {
        await using var app = Host(hasOpenApi: false);

        var failure = await Assert.ThrowsAsync<OptionsValidationException>(
            () => app.StartAsync(TestContext.Current.CancellationToken));

        Assert.Contains("AddOpenApi(\"v1\")", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_host_that_calls_AddOpenApi_starts()
    {
        await using var app = Host(hasOpenApi: true);

        await app.StartAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task The_order_of_AddOpenApi_and_AddModeratoOpenApi_does_not_matter()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        builder.Services.AddModeratoOpenApi();
        builder.Services.AddOpenApi("v1");
        await using var app = builder.Build();

        await app.StartAsync(TestContext.Current.CancellationToken);
    }

    private static WebApplication Host(bool hasOpenApi)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseTestServer();
        builder.Logging.ClearProviders();
        if (hasOpenApi)
            builder.Services.AddOpenApi("v1");
        builder.Services.AddModeratoOpenApi();
        return builder.Build();
    }
}
