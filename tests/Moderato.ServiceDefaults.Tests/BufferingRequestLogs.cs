using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Moderato.ServiceDefaults.Tests;

public sealed class BufferingRequestLogs
{
    private static void Chatty(
        WebApplication app,
        string path,
        Func<HttpContext, Microsoft.AspNetCore.Http.IResult> answer) =>
        app.MapGet(path, (HttpContext context, ILoggerFactory factory) =>
        {
            var log = factory.CreateLogger("Banking");
            log.LogTrace("trace detail");
            log.LogDebug("debug detail");
            log.LogInformation("information line");
            return answer(context);
        });

    private static Task<TestHost> HostWith(
        Action<WebApplication> endpoints,
        Action<WebApplicationBuilder>? build = null) =>
        TestHost.StartAsync(map: routes => endpoints((WebApplication)routes), build: build);

    [Fact]
    public async Task A_successful_request_drops_its_trace_and_debug_logs_and_keeps_the_information_line()
    {
        await using var host = await HostWith(app => Chatty(app, "/ok", _ => TypedResults.Ok()));

        using var response = await host.CreateClient().GetAsync(
            new Uri("/ok", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
        Assert.Contains("information line", host.Logs.Messages);
        Assert.DoesNotContain("debug detail", host.Logs.Messages);
        Assert.DoesNotContain("trace detail", host.Logs.Messages);
    }

    [Fact]
    public async Task A_server_error_flushes_the_buffered_logs()
    {
        await using var host = await HostWith(app => Chatty(app, "/boom", _ => TypedResults.StatusCode(500)));

        using var response = await host.CreateClient().GetAsync(
            new Uri("/boom", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(500, (int)response.StatusCode);
        Assert.Contains("debug detail", host.Logs.Messages);
        Assert.Contains("trace detail", host.Logs.Messages);
    }

    [Fact]
    public async Task An_unhandled_exception_flushes_the_buffered_logs()
    {
        await using var host = await HostWith(
            app => Chatty(app, "/throws", _ => throw new InvalidOperationException("boom")));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            host.CreateClient().GetAsync(new Uri("/throws", UriKind.Relative), TestContext.Current.CancellationToken));

        Assert.Contains("debug detail", host.Logs.Messages);
    }

    [Fact]
    public async Task A_client_error_is_recorded_too()
    {
        await using var host = await HostWith(app => Chatty(app, "/bad", _ => TypedResults.BadRequest()));

        using var response = await host.CreateClient().GetAsync(
            new Uri("/bad", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(400, (int)response.StatusCode);
        Assert.Contains("debug detail", host.Logs.Messages);
    }

    [Fact]
    public async Task One_failing_request_flushes_only_its_own_logs()
    {
        await using var host = await HostWith(app =>
        {
            app.MapGet("/ok", (ILoggerFactory factory) =>
            {
                factory.CreateLogger("Banking").LogDebug("debug of the good request");
                return TypedResults.Ok();
            });
            app.MapGet("/boom", (ILoggerFactory factory) =>
            {
                factory.CreateLogger("Banking").LogDebug("debug of the failing request");
                return TypedResults.StatusCode(500);
            });
        });
        var client = host.CreateClient();

        using var good = await client.GetAsync(new Uri("/ok", UriKind.Relative), TestContext.Current.CancellationToken);
        using var bad = await client.GetAsync(
            new Uri("/boom", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Contains("debug of the failing request", host.Logs.Messages);
        Assert.DoesNotContain("debug of the good request", host.Logs.Messages);
    }

    [Fact]
    public async Task After_a_failure_the_next_successful_request_is_buffered_again()
    {
        // Guards the library's AutoFlushDuration: a non-zero window would write everything for a while after a flush
        // (observed: the default is none).
        await using var host = await HostWith(app =>
        {
            Chatty(app, "/boom", _ => TypedResults.StatusCode(500));
            app.MapGet("/ok", (ILoggerFactory factory) =>
            {
                factory.CreateLogger("Banking").LogDebug("debug after the failure");
                return TypedResults.Ok();
            });
        });
        var client = host.CreateClient();

        using var bad = await client.GetAsync(
            new Uri("/boom", UriKind.Relative),
            TestContext.Current.CancellationToken);
        using var good = await client.GetAsync(new Uri("/ok", UriKind.Relative), TestContext.Current.CancellationToken);

        Assert.DoesNotContain("debug after the failure", host.Logs.Messages);
    }

    [Fact]
    public async Task Warnings_are_never_buffered()
    {
        await using var host = await HostWith(app =>
            app.MapGet("/warn", (ILoggerFactory factory) =>
            {
                factory.CreateLogger("Banking").LogWarning("a warning");
                return TypedResults.Ok();
            }));

        using var response = await host.CreateClient().GetAsync(
            new Uri("/warn", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Contains("a warning", host.Logs.Messages);
    }

    [Fact]
    public async Task Debug_logs_outside_a_request_are_dropped_instead_of_written()
    {
        await using var host = await HostWith(_ => { });

        var log = host.Services.GetRequiredService<ILoggerFactory>().CreateLogger("Worker");
        log.LogDebug("background debug");
        log.LogInformation("background information");

        Assert.Contains("background information", host.Logs.Messages);
        Assert.DoesNotContain("background debug", host.Logs.Messages);
    }

    [Fact]
    public async Task Buffering_can_be_switched_off()
    {
        await using var host = await TestHost.StartAsync(
            map: routes => Chatty((WebApplication)routes, "/ok", _ => TypedResults.Ok()),
            configure: options => options.LogBuffering.IsEnabled = false);

        using var response = await host.CreateClient().GetAsync(
            new Uri("/ok", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.True(response.IsSuccessStatusCode);
        Assert.DoesNotContain("debug detail", host.Logs.Messages);
    }

    [Fact]
    public async Task The_flush_status_threshold_is_configurable()
    {
        await using var host = await TestHost.StartAsync(
            map: routes => Chatty((WebApplication)routes, "/bad", _ => TypedResults.BadRequest()),
            configure: options => options.LogBuffering.FlushFromStatusCode = 500);

        using var response = await host.CreateClient().GetAsync(
            new Uri("/bad", UriKind.Relative),
            TestContext.Current.CancellationToken);

        Assert.Equal(400, (int)response.StatusCode);
        Assert.DoesNotContain("debug detail", host.Logs.Messages);
    }
}
