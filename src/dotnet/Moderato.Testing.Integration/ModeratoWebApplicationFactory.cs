using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Http;
using Microsoft.Extensions.Time.Testing;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;

namespace Moderato.Testing.Integration;

/// <summary>
/// Hosts the app in memory for integration tests: settings (connection strings) override the app's configuration before
/// <c>Program</c> reads it, <see cref="TimeProvider"/> is the <see cref="Time"/> the test controls, the test
/// authentication scheme is the default, and services can be replaced by fakes. Configure before the first client.
/// </summary>
/// <typeparam name="TEntryPoint">A type in the app's entry assembly, usually <c>Program</c>.</typeparam>
public class ModeratoWebApplicationFactory<TEntryPoint> : WebApplicationFactory<TEntryPoint>
    where TEntryPoint : class
{
    private readonly Dictionary<string, string?> _settings = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<Action<IServiceCollection>> _services = [];
    private bool _isConfigured;

    /// <summary>The app's clock. Shared by the tests of a class: set it (<c>SetUtcNow</c>) in each test that depends on it.</summary>
    public FakeTimeProvider Time { get; } = new();

    /// <summary>Overrides one configuration value (key with <c>:</c> separators).</summary>
    /// <param name="key">The configuration key, e.g. <c>Moderato:MultiTenancy:Tenants:0:Id</c>.</param>
    /// <param name="value">The value.</param>
    /// <returns>This factory.</returns>
    public ModeratoWebApplicationFactory<TEntryPoint> WithSetting(string key, string? value)
    {
        ArgumentNullException.ThrowIfNull(key);
        EnsureNotConfigured();
        _settings[key] = value;
        return this;
    }

    /// <summary>Overrides <c>ConnectionStrings:{name}</c>, e.g. with a <see cref="TestDatabase.ConnectionString"/>.</summary>
    /// <param name="name">The connection string name the app reads.</param>
    /// <param name="connectionString">The connection string.</param>
    /// <returns>This factory.</returns>
    public ModeratoWebApplicationFactory<TEntryPoint> WithConnectionString(string name, string connectionString) =>
        WithSetting($"ConnectionStrings:{name}", connectionString);

    /// <summary>Replaces every registration of <typeparamref name="TService"/> with one instance, e.g. a fake for a port.</summary>
    /// <typeparam name="TService">The service type.</typeparam>
    /// <param name="implementation">The instance; a singleton from now on.</param>
    /// <returns>This factory.</returns>
    public ModeratoWebApplicationFactory<TEntryPoint> ReplaceService<TService>(TService implementation)
        where TService : class
    {
        ArgumentNullException.ThrowIfNull(implementation);
        return ConfigureServices(services =>
        {
            services.RemoveAll<TService>();
            services.AddSingleton(implementation);
        });
    }

    /// <summary>Changes the app's services after the app registered its own.</summary>
    /// <param name="configure">Changes the services.</param>
    /// <returns>This factory.</returns>
    public ModeratoWebApplicationFactory<TEntryPoint> ConfigureServices(Action<IServiceCollection> configure)
    {
        ArgumentNullException.ThrowIfNull(configure);
        EnsureNotConfigured();
        _services.Add(configure);
        return this;
    }

    /// <summary>
    /// The in-memory job adapter of the app (<c>jobs.UseInMemory()</c>): <c>Jobs.AdvanceAsync(duration, Time.Advance, ct)</c> moves the clock
    /// and runs what falls due; <c>Scheduled</c>, <c>Recurring</c>, <c>Dead</c> show the state. Starts the app if needed.
    /// </summary>
    /// <exception cref="InvalidOperationException">The app runs its jobs on another adapter (Hangfire).</exception>
    public InMemoryJobs Jobs => Services.GetService<InMemoryJobs>() ?? throw new InvalidOperationException(
        "The app has no in-memory job adapter. Tests run jobs by hand on it: register it with services.AddModeratoJobs(jobs => jobs.UseInMemory()) "
        + "(the host's choice of adapter, e.g. a Host:JobsAdapter setting the fixture sets).");

    /// <summary>
    /// One relay pass (<see cref="OutboxRelay.RelayOnceAsync"/>): every module's committed outbox messages to their subscribers, as
    /// the background relay would. Run it with the relay switched off (<c>Moderato:Messaging:Relay:IsEnabled</c> = <c>false</c>), so the
    /// test decides when messages move. The relay deletes what it sent: read the outbox (<c>ReadOutboxAsync</c>) before.
    /// </summary>
    /// <param name="cancellationToken">Cancels the pass.</param>
    /// <returns>The number of messages relayed.</returns>
    /// <exception cref="InvalidOperationException">The app registers no messaging.</exception>
    public Task<int> RelayAsync(CancellationToken cancellationToken)
    {
        var relay = Services.GetService<OutboxRelay>() ?? throw new InvalidOperationException(
            "The app registers no messaging, so there is no outbox to relay: the host adds it with AddModeratoMessaging(...).");
        return relay.RelayOnceAsync(cancellationToken);
    }

    /// <inheritdoc/>
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        _isConfigured = true;
        foreach (var (key, value) in _settings) builder.UseSetting(key, value);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Time);
            services.AddModeratoTestAuthentication();
            RefuseRealOutboundCalls(services);
            foreach (var configure in _services) configure(services);
        });
    }

    /// <summary>
    /// After the app's registrations, before the test's: a client whose handler is still the real network one only reaches loopback
    /// addresses; a handler a test configured (registered later) replaces this one.
    /// </summary>
    private static void RefuseRealOutboundCalls(IServiceCollection services) =>
        services.ConfigureAll<HttpClientFactoryOptions>(options => options.HttpMessageHandlerBuilderActions.Add(builder =>
        {
            if (builder.PrimaryHandler is HttpClientHandler or SocketsHttpHandler)
                builder.PrimaryHandler = new LoopbackOnlyHandler(builder.Name ?? "(unnamed)", builder.PrimaryHandler);
        }));

    private void EnsureNotConfigured()
    {
        if (_isConfigured)
        {
            throw new InvalidOperationException(
                "The app has started; settings and services are fixed. Configure the factory before creating the first client, "
                + "or use WithWebHostBuilder for a separate app.");
        }
    }
}
