using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Jobs;
using Moderato.Messaging;
#if (serviceBus)
using Moderato.Messaging.AzureServiceBus;
#endif
using Moderato.Testing.Architecture;
using ModeratoApp.Host;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// The adapters are chosen in code (<c>AppModules.cs</c>): in-process in Development and Testing, the app's production
/// adapters elsewhere. <see cref="WebHostOptions.BackgroundWork"/>: subscriptions and jobs run in the web host
/// (default) or in the worker host; a worker needs the adapters that cross processes. Each host registers its own
/// modules (AppModules.cs), so every subscription and job must still have a host that runs it (ADR-0044). Built only;
/// nothing connects.
/// </summary>
public sealed class PlacingTheBackgroundWork
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";
    private static readonly string BackgroundWorkKey = ConfigurationPath.Combine(
        WebHostOptions.Section,
        nameof(WebHostOptions.BackgroundWork));
#if (serviceBus)
    private const string ServiceBusConnectionStringName = "servicebus";
    private static readonly string ServiceBusConnectionStringNameKey = ConfigurationPath.Combine(
        AzureServiceBusOptions.SectionName,
        nameof(AzureServiceBusOptions.ConnectionStringName));
    private const string ServiceBus = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;"
        + "SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";
#endif

    [Theory]
    [InlineData("Development")]
    [InlineData("Testing")]
    public void Development_and_Testing_run_the_in_process_adapters(string environment)
    {
        using var web = Web(environment, []);

        Assert.Equal((false, false), CrossesProcesses(web));
    }

    [Fact]
    public void By_default_the_web_host_receives_messages_and_runs_the_jobs_itself()
    {
        using var web = Web("Production", ProductionSettings());

        Assert.Equal((true, true), Runs(web));
    }
#if (hangfire && serviceBus)

    [Fact]
    public void Outside_Development_and_Testing_the_host_runs_Azure_Service_Bus_and_Hangfire()
    {
        using var web = Web("Production", ProductionSettings());

        Assert.Equal((true, true), CrossesProcesses(web));
    }

    [Fact]
    public void With_a_worker_the_web_host_only_sends_and_enqueues()
    {
        using var web = Web("Production", ProductionSettings((BackgroundWorkKey, nameof(BackgroundWork.Worker))));

        Assert.Equal((false, false), Runs(web));
    }

    [Fact]
    public void A_web_host_with_a_worker_does_not_start_in_Testing()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => Web("Testing", new() { [BackgroundWorkKey] = nameof(BackgroundWork.Worker) }));

        Assert.Contains("Azure Service Bus", failure.Message, StringComparison.Ordinal);
    }
#else

    [Fact]
    public void A_web_host_with_a_worker_but_the_in_process_adapters_does_not_start()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => Web("Production", ProductionSettings((BackgroundWorkKey, nameof(BackgroundWork.Worker)))));

        Assert.Contains("Azure Service Bus", failure.Message, StringComparison.Ordinal);
    }
#endif

    [Fact]
    public void A_web_host_with_an_unknown_background_work_does_not_start()
    {
        var failure = Assert.Throws<InvalidOperationException>(
            () => Web("Testing", new() { [BackgroundWorkKey] = "Elsewhere" }));

        Assert.Contains(BackgroundWorkKey, failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// With the in-process adapters this proves the wiring only (the host receives and processes its own work), not
    /// cross-process coverage: that needs out-of-process adapters and a second host.
    /// </summary>
    [Fact]
    public void Every_subscription_and_job_has_a_host_with_the_default_settings()
    {
        using var web = Web("Testing", []);

        HostConventions.EverySubscriptionAndJobHasAHost(web.Services);
    }
#if (worker)

    [Fact]
    public void The_worker_host_receives_messages_and_runs_the_jobs()
    {
        using var worker = Worker();

        Assert.Equal((true, true), Runs(worker));
    }

    [Fact]
    public void Every_subscription_and_job_has_a_host_when_the_worker_runs_the_background_work()
    {
        using var web = Web("Production", ProductionSettings((BackgroundWorkKey, nameof(BackgroundWork.Worker))));
        using var worker = Worker();

        HostConventions.EverySubscriptionAndJobHasAHost(web.Services, worker.Services);
    }

    private static IHost Worker()
    {
        // Command-line settings: the test output holds the web host's appsettings.json too.
        string[] args =
        [
            "--environment=Testing",
            $"--{ServiceBusConnectionStringNameKey}={ServiceBusConnectionStringName}",
            $"--{ConnectionString(ServiceBusConnectionStringName)}={ServiceBus}",
            $"--{ConnectionString(HostSettings.DefaultConnectionStringName)}={Unused}",
            $"--{ConnectionString(HostSettings.AuditConnectionStringName)}={Unused}",
            $"--{ConnectionString(HostSettings.JobsConnectionStringName)}={Unused}",
        ];
        return ModeratoApp.Worker.Program.CreateBuilder(args).Build();
    }
#endif

    private static Dictionary<string, string?> ProductionSettings(params (string Key, string Value)[] more)
    {
        var settings = new Dictionary<string, string?>
        {
#if (serviceBus)
            [ServiceBusConnectionStringNameKey] = ServiceBusConnectionStringName,
            [ConnectionString(ServiceBusConnectionStringName)] = ServiceBus,
#endif
            [ConnectionString(HostSettings.JobsConnectionStringName)] = Unused,
        };
        foreach (var (key, value) in more)
            settings[key] = value;
        return settings;
    }

    // The web host's modules and adapters, as its Program.cs adds them (AppModules.cs), on an empty builder.
    private static IHost Web(string environment, Dictionary<string, string?> settings)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder(
            new HostApplicationBuilderSettings { EnvironmentName = environment });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [ConnectionString(HostSettings.DefaultConnectionStringName)] = Unused,
            [ConnectionString(HostSettings.AuditConnectionStringName)] = Unused,
        });
        builder.AddAppModules();
        return builder.Build();
    }

    private static string ConnectionString(string name) =>
        ConfigurationPath.Combine(HostSettings.ConnectionStringsSection, name);

    private static (bool Messages, bool Jobs) CrossesProcesses(IHost host) =>
        (
            host.Services.GetRequiredService<MessageReceiving>().IsCrossProcess,
            host.Services.GetRequiredService<JobProcessing>().IsCrossProcess);

    private static (bool IsReceiving, bool IsProcessing) Runs(IHost host) =>
        (
            host.Services.GetRequiredService<MessageReceiving>().IsEnabled,
            host.Services.GetRequiredService<JobProcessing>().IsEnabled);
}
