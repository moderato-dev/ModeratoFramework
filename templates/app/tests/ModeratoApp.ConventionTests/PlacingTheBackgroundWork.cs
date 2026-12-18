using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Moderato.Jobs;
using Moderato.Messaging;
using Moderato.Testing.Architecture;
using ModeratoApp.Host;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// <see cref="HostSettings.BackgroundWork"/>: subscriptions and jobs run in the web host (default) or in the worker host; a worker
/// needs the adapters that cross processes. Each host registers its own modules (AppModules.cs), so every subscription and job
/// must still have a host that runs it (ADR-0044). Built only; nothing connects.
/// </summary>
public sealed class PlacingTheBackgroundWork
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";
    private const string ServiceBus = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;";

    [Fact]
    public void By_default_the_web_host_receives_messages_and_runs_the_jobs_itself()
    {
        using var web = Web(OutOfProcessAdapters());

        Assert.Equal((true, true), Runs(web));
    }

    [Fact]
    public void With_a_worker_the_web_host_only_sends_and_enqueues()
    {
        using var web = Web(OutOfProcessAdapters((HostSettings.BackgroundWork, "Worker")));

        Assert.Equal((false, false), Runs(web));
    }

    [Fact]
    public void A_web_host_with_a_worker_but_the_in_process_adapters_does_not_start()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Web(new() { [HostSettings.BackgroundWork] = "Worker" }));

        Assert.Contains("AzureServiceBus", failure.Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// With the default in-process adapters this proves the wiring only (the host receives and processes its own work), not
    /// cross-process coverage: that needs out-of-process adapters and a second host.
    /// </summary>
    [Fact]
    public void Every_subscription_and_job_has_a_host_with_the_default_settings()
    {
        using var web = Web([]);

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
        using var web = Web(OutOfProcessAdapters((HostSettings.BackgroundWork, "Worker")));
        using var worker = Worker();

        HostConventions.EverySubscriptionAndJobHasAHost(web.Services, worker.Services);
    }

    private static IHost Worker()
    {
        // Command-line settings: the test output holds the web host's appsettings.json too.
        string[] args =
        [
            "--environment=Testing",
            "--Moderato:Messaging:AzureServiceBus:ConnectionStringName=servicebus",
            $"--ConnectionStrings:servicebus={ServiceBus}",
            $"--ConnectionStrings:Default={Unused}",
            $"--ConnectionStrings:Audit={Unused}",
            $"--ConnectionStrings:Jobs={Unused}",
        ];
        return ModeratoApp.Worker.Program.CreateBuilder(args).Build();
    }
#endif

    private static Dictionary<string, string?> OutOfProcessAdapters(params (string Key, string Value)[] more)
    {
        var settings = new Dictionary<string, string?>
        {
            [HostSettings.MessagingTransport] = "AzureServiceBus",
            [HostSettings.JobsAdapter] = "Hangfire",
            ["Moderato:Messaging:AzureServiceBus:ConnectionStringName"] = "servicebus",
            ["ConnectionStrings:servicebus"] = ServiceBus,
            [$"ConnectionStrings:{HostSettings.JobsConnectionStringName}"] = Unused,
        };
        foreach (var (key, value) in more)
            settings[key] = value;
        return settings;
    }

    // The web host's modules and adapters, as its Program.cs adds them (AppModules.cs), on an empty builder.
    private static IHost Web(Dictionary<string, string?> settings)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"ConnectionStrings:{HostSettings.DefaultConnectionStringName}"] = Unused,
            [$"ConnectionStrings:{HostSettings.AuditConnectionStringName}"] = Unused,
        });
        builder.AddAppModules();
        return builder.Build();
    }

    private static (bool IsReceiving, bool IsProcessing) Runs(IHost host) =>
        (host.Services.GetRequiredService<MessageReceiving>().IsEnabled, host.Services.GetRequiredService<JobProcessing>().IsEnabled);
}
