using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Moderato.ServiceDefaults.Tests;

/// <summary>
/// The services of a request log while they are disposed (a DbContext does), after the response: on Kestrel, because
/// an exception there ends the connection.
/// </summary>
public sealed class LoggingWhileTheRequestEnds
{
    private static async Task<(WebApplication App, RecordingLogs Logs)> StartAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Production" });
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));
        var logs = new RecordingLogs();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);
        builder.AddModeratoServiceDefaults();
        builder.Services.AddScoped(
            services => new ChattyOnDispose(services.GetRequiredService<ILogger<ChattyOnDispose>>()));

        var app = builder.Build();
        app.UseModeratoServiceDefaults();
        app.MapGet("/ok", (ChattyOnDispose _) => TypedResults.Ok());
        app.MapGet("/late-failure", (HttpContext context, ChattyOnDispose _) =>
        {
            context.Response.OnCompleted(() => throw new InvalidOperationException("late failure"));
            return TypedResults.Ok();
        });
        await app.StartAsync(TestContext.Current.CancellationToken);
        return (app, logs);
    }

    [Theory]
    [InlineData("/ok")]
    [InlineData("/late-failure")]
    public async Task The_connection_stays_open_for_the_next_request(string path)
    {
        var (app, logs) = await StartAsync();
        await using var _ = app;
        var connections = 0;
        using var handler = new SocketsHttpHandler
        {
            ConnectCallback = async (context, token) =>
            {
                Interlocked.Increment(ref connections);
                var socket = new Socket(
                    SocketType.Stream,
                    ProtocolType.Tcp);
                await socket.ConnectAsync(context.DnsEndPoint, token);
                return new NetworkStream(socket, ownsSocket: true);
            },
        };
        using var client = new HttpClient(handler) { BaseAddress = new Uri(app.Urls.Single()) };

        for (var request = 0; request < 3; request++)
        {
            using var response = await client.GetAsync(
                new Uri(path, UriKind.Relative),
                TestContext.Current.CancellationToken);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }

        await app.StopAsync(TestContext.Current.CancellationToken);
        Assert.Equal(1, connections);
        Assert.DoesNotContain("Connection processing ended abnormally.", logs.Messages);
    }

    [Fact]
    public async Task Warnings_are_written_and_debug_logs_are_dropped()
    {
        var (app, logs) = await StartAsync();
        await using var _ = app;
        using var client = new HttpClient { BaseAddress = new Uri(app.Urls.Single()) };

        using var response = await client.GetAsync(
            new Uri("/ok", UriKind.Relative),
            TestContext.Current.CancellationToken);
        await app.StopAsync(TestContext.Current.CancellationToken);

        Assert.Contains("warning while disposing", logs.Messages);
        Assert.DoesNotContain("debug while disposing", logs.Messages);
    }

    private sealed class ChattyOnDispose(
        ILogger<ChattyOnDispose> logger
    ) : IDisposable
    {
        public void Dispose()
        {
            logger.LogDebug("debug while disposing");
            logger.LogWarning("warning while disposing");
        }
    }
}
