using Moderato.Testing.Integration;
using Ticketing.Host;

namespace Ticketing.FlowTests.Fixtures;

/// <summary>
/// The same host on the production adapters: Azure Service Bus (the emulator of <c>compose.yaml</c>, profile <c>servicebus</c>,
/// topology from <c>compose/servicebus-emulator.json</c>) and Hangfire (schema <c>hangfire</c> in the test database, installed by
/// `migrate`). The relay stays manual so a round is deterministic on the sending side; the Service Bus processors and the
/// Hangfire workers run for real and are waited for. The clock stays fake: Hangfire polls on it, so every round moves it a second.
/// Opt-in: <c>-p:ModeratoServiceBusTests=true</c> and <c>MODERATO_TEST_SERVICEBUS</c> = the emulator's connection string.
/// </summary>
public sealed class ServiceBusTicketingApi(TestSqlServer sqlServer) : TicketingApi(sqlServer)
{
    public const string ConnectionStringVariable = "MODERATO_TEST_SERVICEBUS";

    private static readonly TimeSpan Round = TimeSpan.FromMilliseconds(250);

    /// <summary>The emulator's connection string, or <see langword="null"/> when this run has no Service Bus.</summary>
    public static string? ServiceBusConnectionString => Environment.GetEnvironmentVariable(ConnectionStringVariable) is { Length: > 0 } value ? value : null;

    protected override IReadOnlyDictionary<string, string?> MigrationSettings(string connectionString) => new Dictionary<string, string?>
    {
        [HostSettings.JobsAdapter] = "Hangfire",
        [$"ConnectionStrings:{HostSettings.JobsConnectionStringName}"] = connectionString,
    };

    protected override void ConfigureTransport(ModeratoWebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        factory
            .WithSetting(HostSettings.MessagingTransport, "AzureServiceBus")
            .WithConnectionString("servicebus", ServiceBusConnectionString
                ?? throw new InvalidOperationException($"Set {ConnectionStringVariable} to the emulator's connection string (or leave out -p:ModeratoServiceBusTests=true)."))
            .WithSetting("Moderato:Messaging:AzureServiceBus:ConnectionStringName", "servicebus")
            .WithSetting("Moderato:Messaging:AzureServiceBus:SessionIdleTimeout", "00:00:00.200")
            .WithSetting(HostSettings.JobsAdapter, "Hangfire")
            .WithConnectionString(HostSettings.JobsConnectionStringName, Database.ConnectionString);
    }

    /// <summary>Relays, moves the clock a second and waits a moment, until <paramref name="isDone"/> holds or the patience runs out.</summary>
    public override async Task SettleAsync(Func<Task<bool>> isDone, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isDone);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (waited.Elapsed < SettleTimeout)
        {
            await RelayAsync(cancellationToken);
            Time.Advance(TimeSpan.FromSeconds(1));
            if (await isDone()) return;
            await Task.Delay(Round, cancellationToken);
        }

        Assert.Fail($"The flow did not reach the expected state within {SettleTimeout} on Service Bus and Hangfire.");
    }

    /// <summary>
    /// Stops the host. Stopping it on these adapters throws in the framework (Moderato 0.1.0: <c>HangfireJobsServer.StopAsync</c> a
    /// <c>NullReferenceException</c>; <c>OutboxRelayService</c> and <c>ServiceBusProcessorHost</c> an <c>ObjectDisposedException</c>,
    /// docs/framework-gaps.md): reported to the test output, not failed on, so the database is still dropped.
    /// </summary>
    protected override async ValueTask DisposeAsyncCore()
    {
        try
        {
            await base.DisposeAsyncCore();
        }
        catch (Exception exception) when (exception is AggregateException or NullReferenceException or ObjectDisposedException)
        {
            TestContext.Current.SendDiagnosticMessage($"Stopping the host on Service Bus and Hangfire threw: {exception.GetType().Name}: {exception.Message}");
        }
    }

    /// <summary>Moves the clock past <paramref name="duration"/>; Hangfire's delayed-job scheduler polls on it and enqueues what fell due.</summary>
    public override Task PassAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        Time.Advance(duration);
        return Task.CompletedTask;
    }
}

/// <summary>
/// One Service Bus namespace serves every host of the run, and each host consumes every subscription: two test classes at once
/// would take each other's messages into the wrong database. The Service Bus classes run one after the other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OneServiceBusNamespace
{
    public const string Name = "service-bus";
}
