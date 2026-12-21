using System.Reflection;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry;
using OpenTelemetry.Trace;

namespace Moderato.ServiceDefaults.Tests;

public sealed class ExposingTheAppVersion
{
    private static async Task<string?> VersionHeaderOfAsync(TestHost host, string path)
    {
        using var response = await host.CreateClient().GetAsync(
            new Uri(path, UriKind.Relative),
            TestContext.Current.CancellationToken);
        return response.Headers.TryGetValues(ModeratoAppVersion.HeaderName, out var values) ? values.Single() : null;
    }

    [Fact]
    public async Task Every_API_response_carries_the_app_version_header()
    {
        await using var host = await TestHost.StartAsync(
            map: app => app.MapGet("/api/ping", () => "pong"),
            configure: options => options.ServiceVersion = "2026.3.1");

        Assert.Equal("2026.3.1", await VersionHeaderOfAsync(host, "/api/ping"));
    }

    [Fact]
    public async Task An_unhandled_exception_answered_with_500_still_carries_the_app_version_header()
    {
        await using var host = await TestHost.StartAsync(
            map: endpoints =>
            {
                ((IApplicationBuilder)endpoints).UseExceptionHandler(failure => failure.Run(context =>
                {
                    context.Response.StatusCode = StatusCodes.Status500InternalServerError;
                    return Task.CompletedTask;
                }));
                endpoints.MapGet("/api/boom", string () => throw new InvalidOperationException("boom"));
            },
            configure: options => options.ServiceVersion = "2026.3.1");
        using var response = await host.CreateClient().GetAsync(
            new Uri("/api/boom", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(System.Net.HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.Equal("2026.3.1", response.Headers.GetValues(ModeratoAppVersion.HeaderName).Single());
    }

    [Fact]
    public async Task An_unknown_route_answered_with_404_still_carries_the_app_version_header()
    {
        await using var host = await TestHost.StartAsync(configure: options => options.ServiceVersion = "2026.3.1");

        Assert.Equal("2026.3.1", await VersionHeaderOfAsync(host, "/api/nothing-here"));
    }

    [Fact]
    public async Task A_health_probe_shows_the_app_version()
    {
        await using var host = await TestHost.StartAsync(configure: options => options.ServiceVersion = "2026.3.1");

        Assert.Equal("2026.3.1", await VersionHeaderOfAsync(host, ModeratoHealth.LivePath));
    }

    [Fact]
    public async Task The_version_defaults_to_the_informational_version_of_the_app_without_build_metadata()
    {
        var informational = Assembly.GetEntryAssembly()!
            .GetCustomAttribute<AssemblyInformationalVersionAttribute>()!
            .InformationalVersion;
        await using var host = await TestHost.StartAsync();

        Assert.Equal(informational.Split('+')[0], await VersionHeaderOfAsync(host, ModeratoHealth.LivePath));
    }

    [Fact]
    public async Task Telemetry_reports_the_app_version_as_service_version()
    {
        await using var host = await TestHost.StartAsync(configure: options => options.ServiceVersion = "2026.3.1");

        var resource = host.Services.GetRequiredService<TracerProvider>().GetResource();

        Assert.Contains(
            resource.Attributes,
            attribute => attribute.Key == "service.version" && Equals(attribute.Value, "2026.3.1"));
    }

    [Fact]
    public void A_cross_origin_frontend_can_read_the_version_header()
    {
        Assert.Contains(ModeratoAppVersion.HeaderName, new ServiceDefaultsCorsOptions().ExposedHeaders);
    }
}
