using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Time.Testing;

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

    private readonly IHost _host;

    private Outbound(IHost host, ScriptedHandler network, FakeTimeProvider time)
    {
        _host = host;
        Network = network;
        Time = time;
    }

    public ScriptedHandler Network { get; }

    public FakeTimeProvider Time { get; }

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
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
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

    /// <summary>
    /// Completes a call that waits on fake time (backoff, timeouts) by moving the clock in small steps.
    /// </summary>
    public async Task<T> RunAsync<T>(Task<T> call)
    {
        for (var step = 0; step < 5_000_000 && !call.IsCompleted; step++)
        {
            Time.Advance(TimeSpan.FromMilliseconds(50));
            await Task.Yield();
        }

        Assert.True(call.IsCompleted, "The call did not finish within the fake time budget.");
        return await call;
    }

    public async ValueTask DisposeAsync()
    {
        await _host.StopAsync(TestContext.Current.CancellationToken);
        _host.Dispose();
    }
}
