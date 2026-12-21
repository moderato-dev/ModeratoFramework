using Microsoft.Extensions.Configuration;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Testing.Integration;
using Ticketing.Host;

namespace Ticketing.FlowTests.Fixtures;

public sealed class ServiceBusTicketingApi(
    TestSqlServer sqlServer
) : TicketingApi(sqlServer)
{
    public const string ConnectionStringVariable = "MODERATO_TEST_SERVICEBUS";

    private const string ServiceBusConnectionStringName = "servicebus";

    private static readonly TimeSpan Round = TimeSpan.FromMilliseconds(250);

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

    public override Task PassAsync(TimeSpan duration, CancellationToken cancellationToken)
    {
        Time.Advance(duration);
        return Task.CompletedTask;
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class OneServiceBusNamespace
{
    public const string Name = "service-bus";
}
