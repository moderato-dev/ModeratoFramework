using System.Diagnostics;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Moderato.Http.Tests;

/// <summary>The adapter's typed client.</summary>
public sealed class PaymentsClient(
    HttpClient http
)
{
    public HttpClient Http { get; } = http;
}

/// <summary>A host with one outbound client ("payments") on a scripted network and fake time.</summary>
internal sealed class Outbound : IAsyncDisposable
{
    public const string ClientName = "payments";

    public static readonly TimeSpan ClockStep = TimeSpan.FromMilliseconds(50);

    private static readonly TimeSpan RealTimeBudget = TimeSpan.FromSeconds(30);

    private readonly IHost _host;

    private Outbound(IHost host, ScriptedHandler network, BackoffTrackingTimeProvider time)
    {
        _host = host;
        Network = network;
        Time = time;
    }

    public ScriptedHandler Network { get; }

    public BackoffTrackingTimeProvider Time { get; }

    public IServiceProvider Services => _host.Services;

    public PaymentsClient Client => Services.GetRequiredService<PaymentsClient>();

    public static async Task<Outbound> StartAsync(
        Action<ModeratoHttpClientOptions>? configure = null,
        Action<IHttpClientBuilder>? builder = null,
        Action<IServiceCollection>? services = null,
        string environment = "Development",
        Dictionary<string, string?>? configuration = null)
    {
        var network = new ScriptedHandler();
        var time = new BackoffTrackingTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var host = Host.CreateApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = environment });
        if (configuration is not null)
            host.Configuration.AddInMemoryCollection(configuration);
        host.Services.AddSingleton<TimeProvider>(time);
        var client = host.Services.AddModeratoHttpClient<PaymentsClient>(ClientName, options =>
        {
            options.BaseAddress = new Uri("https://payments.example.com/");
            configure?.Invoke(options);
        });
        builder?.Invoke(client);
        client.ConfigurePrimaryHttpMessageHandler(() => network);
        services?.Invoke(host.Services);

        var app = host.Build();
        await app.StartAsync(TestContext.Current.CancellationToken);
        return new Outbound(app, network, time);
    }

    /// <summary>Starts a host that must refuse its settings; returns the validation messages.</summary>
    public static async Task<string> StartFailingAsync(
        Action<ModeratoHttpClientOptions>? configure = null, string environment = "Development")
    {
        try
        {
            await using var started = await StartAsync(configure, environment: environment);
        }
        catch (Exception exception) when (Flatten(exception).Any(inner => inner is OptionsValidationException))
        {
            return string.Join(
                " | ",
                Flatten(exception).OfType<OptionsValidationException>().Select(inner => inner.Message).Distinct(
                    StringComparer.Ordinal));
        }

        throw new InvalidOperationException("The host started although its settings are invalid.");
    }

    private static IEnumerable<Exception> Flatten(Exception exception) =>
        exception is AggregateException aggregate ? aggregate.InnerExceptions.SelectMany(Flatten) : [exception];

    /// <summary>Completes a call that waits on fake time (backoff, timeouts).</summary>
    public async Task<T> RunAsync<T>(Task<T> call)
    {
        while (await WaitsOnTimeAsync(call))
            Time.Advance(ClockStep);

        return await call;
    }

    /// <summary>
    /// True once the call waits on fake time (a hanging attempt or a backoff), false once it completed. Move the clock
    /// only then: while the pipeline still works, a moving clock lets later timeouts pass before their turn.
    /// </summary>
    public async Task<bool> WaitsOnTimeAsync(Task call)
    {
        var elapsed = Stopwatch.StartNew();
        while (!call.IsCompleted)
        {
            if (Network.HasHangingAttempt || Time.HasPendingBackoff)
                return true;

            Assert.True(elapsed.Elapsed < RealTimeBudget, "The call neither finished nor waited on fake time.");
            await Task.Delay(1, TestContext.Current.CancellationToken);
        }

        return false;
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(TestContext.Current.CancellationToken);
        _host.Dispose();
    }
}
