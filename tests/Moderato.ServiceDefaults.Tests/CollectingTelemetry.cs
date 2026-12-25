using System.Diagnostics;
using System.Diagnostics.Metrics;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Jobs;
using Moderato.Messaging;
using OpenTelemetry.Metrics;

namespace Moderato.ServiceDefaults.Tests;

public sealed class CollectingTelemetry
{
    private static async Task<(TestHost Host, InMemoryTelemetry Telemetry)> StartAsync(
        Dictionary<string, string?>? configuration = null,
        Action<Microsoft.AspNetCore.Routing.IEndpointRouteBuilder>? map = null)
    {
        var telemetry = new InMemoryTelemetry();
        var host = await TestHost.StartAsync(
            map: map,
            build: builder => telemetry.AddTo(builder.Services),
            configuration: configuration);
        return (host, telemetry);
    }

    [Theory]
    [InlineData(ContextTelemetry.ActivitySourceName)]
    [InlineData(MessagingTelemetry.ActivitySourceName)]
    [InlineData(JobsTelemetry.ActivitySourceName)]
    [InlineData("Moderato.Mcp")]
    [InlineData("Experimental.ModelContextProtocol")]
    public async Task Spans_of_the_Moderato_sources_are_collected(string sourceName)
    {
        var (host, telemetry) = await StartAsync();
        await using var _ = host;
        using var source = new ActivitySource(sourceName);

        using (var activity = source.StartActivity("work"))
            Assert.NotNull(activity);

        Assert.Contains((sourceName, "work"), telemetry.Spans);
    }

    [Fact]
    public async Task A_source_that_is_not_registered_is_not_collected()
    {
        var (host, telemetry) = await StartAsync();
        await using var _ = host;
        using var source = new ActivitySource("Someone.Else");

        using (var activity = source.StartActivity("work"))
            Assert.Null(activity);

        Assert.DoesNotContain(telemetry.Spans, span => span.Source == "Someone.Else");
    }

    [Theory]
    [InlineData(MessagingTelemetry.MeterName)]
    [InlineData(JobsTelemetry.MeterName)]
    [InlineData("Moderato.Files")]
    [InlineData("Moderato.Mcp")]
    [InlineData("Experimental.ModelContextProtocol")]
    public async Task Metrics_of_the_Moderato_meters_are_collected(string meterName)
    {
        var (host, telemetry) = await StartAsync();
        await using var _ = host;
        using var meter = new Meter(meterName);
        var counter = meter.CreateCounter<long>("moderato.test.counter");

        counter.Add(1);
        Assert.True(host.Services.GetRequiredService<MeterProvider>().ForceFlush(10_000));

        Assert.Contains((meterName, "moderato.test.counter"), telemetry.Metrics);
    }

    [Fact]
    public async Task A_request_produces_a_server_span_but_health_probes_do_not()
    {
        var (host, telemetry) = await StartAsync(map: routes => routes.MapGet("/ping", () => TypedResults.Ok()));
        await using var _ = host;
        var client = host.CreateClient();

        using var ping = await client.GetAsync(
            new Uri("/ping", UriKind.Relative),
            TestContext.Current.CancellationToken);
        using var live = await client.GetAsync(
            new Uri("/health/live", UriKind.Relative),
            TestContext.Current.CancellationToken);

        await telemetry.WaitForSpanAsync("GET /ping");
        // Activity sources are process-wide: spans of requests of other hosts running in parallel may show up too.
        Assert.Contains(("Microsoft.AspNetCore", "GET /ping"), telemetry.Spans);
        Assert.DoesNotContain(
            telemetry.Spans,
            span => span.Name.Contains("health", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Request_metrics_are_collected_from_ASP_NET_Core_and_the_runtime()
    {
        var (host, telemetry) = await StartAsync(map: routes => routes.MapGet("/ping", () => TypedResults.Ok()));
        await using var _ = host;
        using var ping = await host.CreateClient().GetAsync(
            new Uri("/ping", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.True(host.Services.GetRequiredService<MeterProvider>().ForceFlush(10_000));

        Assert.Contains(telemetry.Metrics, metric => metric.Meter == "Microsoft.AspNetCore.Hosting");
        Assert.Contains(telemetry.Metrics, metric => metric.Meter == "System.Runtime");
    }

    [Fact]
    public async Task The_OTLP_exporter_is_added_when_the_endpoint_is_configured_and_the_host_still_runs()
    {
        var (host, _) = await StartAsync(new() { ["OTEL_EXPORTER_OTLP_ENDPOINT"] = "http://127.0.0.1:1" });
        await using var _ = host;

        using var response = await host.CreateClient().GetAsync(
            new Uri("/health/live", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Azure_Monitor_is_added_when_its_connection_string_is_configured_and_the_host_still_runs()
    {
        var (host, _) = await StartAsync(new()
        {
            [
                "APPLICATIONINSIGHTS_CONNECTION_STRING"] = "InstrumentationKey=00000000-0000-0000-0000-000000000000;"
                    + "IngestionEndpoint=http://127.0.0.1:1/",
        });
        await using var _ = host;

        using var response = await host.CreateClient().GetAsync(
            new Uri("/health/live", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
    }

    [Fact]
    public async Task Without_any_exporter_configured_the_host_starts_without_failure()
    {
        var (host, _) = await StartAsync();
        await using var _ = host;

        using var response = await host.CreateClient().GetAsync(
            new Uri("/health/live", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
    }
}
