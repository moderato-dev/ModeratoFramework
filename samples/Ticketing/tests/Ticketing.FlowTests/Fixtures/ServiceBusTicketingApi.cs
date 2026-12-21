using Microsoft.Extensions.Configuration;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Testing.Integration;
using Ticketing.Host;

namespace Ticketing.FlowTests.Fixtures;

/// <summary>
/// The same host on the production adapters, which replace the in-process ones the host runs in Testing: Azure Service
/// Bus (the emulator of <c>compose.yaml</c>, profile <c>servicebus</c>, topology from
/// <c>compose/servicebus-emulator.json</c>) and Hangfire (schema <c>hangfire</c> in the test database, installed by the
/// Migrator). The relay stays manual so a round is deterministic on the sending side; the Service Bus processors and
/// the Hangfire workers run for real and are waited for. The clock stays fake: Hangfire polls on it, so every round
/// moves it a second. Opt-in: <c>-p:ModeratoServiceBusTests=true</c> and <c>MODERATO_TEST_SERVICEBUS</c> = the
/// emulator's connection string.
/// </summary>
public sealed class ServiceBusTicketingApi(
    TestSqlServer sqlServer
) : TicketingApi(sqlServer)
{
    public const string ConnectionStringVariable = "MODERATO_TEST_SERVICEBUS";

    private const string ServiceBusConnectionStringName = "servicebus";

    private static readonly TimeSpan Round = TimeSpan.FromMilliseconds(250);

    /// <summary>The emulator's connection string, or <see langword="null"/> when this run has no Service Bus.</summary>
    public static string? ServiceBusConnectionString =>
        Environment.GetEnvironmentVariable(ConnectionStringVariable) is { Length: > 0 } value ? value : null;

    protected override void ConfigureTransport(ModeratoWebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        factory
            .WithConnectionString(ServiceBusConnectionStringName, ServiceBusConnectionString
                ?? throw new InvalidOperationException(
                    $"Set {ConnectionStringVariable} to the emulator's connection string (or leave out "
                    + "-p:ModeratoServiceBusTests=true)."))
            .WithSetting(
                ConfigurationPath.Combine(
                    AzureServiceBusOptions.SectionName,
                    nameof(AzureServiceBusOptions.ConnectionStringName)),
                ServiceBusConnectionStringName)
            .WithSetting(
                ConfigurationPath.Combine(
                    AzureServiceBusOptions.SectionName,
                    nameof(AzureServiceBusOptions.SessionIdleTimeout)),
                "00:00:00.200")
            .WithConnectionString(HostSettings.JobsConnectionStringName, Database.ConnectionString)
            .ConfigureServices(services => services
                .ReplaceModeratoMessagingTransport(messaging => messaging.UseAzureServiceBus())
                .ReplaceModeratoJobsAdapter(jobs => jobs.UseHangfire(HostSettings.JobsConnectionStringName)));
    }

    /// <summary>
    /// Relays, moves the clock a second and waits a moment, until <paramref name="isDone"/> holds or the patience runs
    /// out.
    /// </summary>
    public override async Task SettleAsync(Func<Task<bool>> isDone, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(isDone);
        var waited = System.Diagnostics.Stopwatch.StartNew();
        while (waited.Elapsed < SettleTimeout)
        {
            await RelayAsync(cancellationToken);
            Time.Advance(TimeSpan.FromSeconds(1));
            if (await isDone())
                return;

            await Task.Delay(Round, cancellationToken);
        }

        Assert.Fail($"The flow did not reach the expected state within {SettleTimeout} on Service Bus and Hangfire.");
    }

    /// <summary>
    /// Moves the clock past <paramref name="duration"/>; Hangfire's delayed-job scheduler polls on it and enqueues what
    /// fell due.
    /// </summary>
    public override Task PassAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        Time.Advance(duration);
        return Task.CompletedTask;
    }
}

/// <summary>
/// One Service Bus namespace serves every host of the run, and each host consumes every subscription: two test classes
/// at once would take each other's messages into the wrong database. The Service Bus classes run one after the other.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OneServiceBusNamespace
{
    public const string Name = "service-bus";
}
