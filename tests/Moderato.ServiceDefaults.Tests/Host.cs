using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;

namespace Moderato.ServiceDefaults.Tests;

/// <summary>
/// A minimal host with the defaults on a <see cref="TestServer"/>, the way an app's Program.cs wires them.
/// </summary>
internal sealed class TestHost : IAsyncDisposable
{
    private readonly WebApplication _app;
    private readonly List<HttpClient> _clients = [];

    private TestHost(WebApplication app, RecordingLogs logs)
    {
        _app = app;
        Logs = logs;
    }

    public RecordingLogs Logs { get; }

    public IServiceProvider Services => _app.Services;

    public static async Task<TestHost> StartAsync(
        Action<IEndpointRouteBuilder>? map = null,
        Action<ModeratoServiceDefaultsOptions>? configure = null,
        Action<WebApplicationBuilder>? build = null,
        string environment = "Production",
        Dictionary<string, string?>? configuration = null)
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = environment });
        builder.WebHost.UseTestServer();
        if (configuration is not null)
            builder.Configuration.AddInMemoryCollection(configuration);
        var logs = new RecordingLogs();
        builder.Logging.ClearProviders();
        builder.Logging.AddProvider(logs);
        builder.AddModeratoServiceDefaults(configure);
        build?.Invoke(builder);

        var app = builder.Build();
        app.UseModeratoServiceDefaults();
        map?.Invoke(app);
        app.MapModeratoHealthEndpoints();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new TestHost(app, logs);
    }

    /// <summary>A client of the host; disposed with it. HTTPS by default, so HSTS applies.</summary>
    public HttpClient CreateClient(string baseAddress = "https://localhost")
    {
        var client = new HttpClient(_app.GetTestServer().CreateHandler()) { BaseAddress = new Uri(baseAddress) };
        _clients.Add(client);
        return client;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var client in _clients)
            client.Dispose();
        await _app.StopAsync(TestContext.Current.CancellationToken);
        await _app.DisposeAsync();
    }
}
