using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.Jobs.Hangfire;
using Moderato.Messaging.AzureServiceBus;
using ModeratoApp.Composition;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// <see cref="HostSettings.BackgroundWork"/>: subscriptions and jobs run in the web host (default) or in the worker host; a worker
/// needs the adapters that cross processes. Built only (validated container); nothing connects.
/// </summary>
public sealed class PlacingTheBackgroundWork
{
    private const string Unused = "Server=unused;Database=unused;Integrated Security=true;TrustServerCertificate=true";

    [Fact]
    public void By_default_the_web_host_receives_messages_and_runs_the_jobs_itself()
    {
        using var host = Build(HostKind.Web, OutOfProcessAdapters());

        Assert.Equal((true, true), Receiving(host));
    }

    [Fact]
    public void With_a_worker_the_web_host_only_sends_and_enqueues()
    {
        using var host = Build(HostKind.Web, OutOfProcessAdapters((HostSettings.BackgroundWork, "Worker")));

        Assert.Equal((false, false), Receiving(host));
    }

    [Fact]
    public void The_worker_host_receives_messages_and_runs_the_jobs()
    {
        using var host = Build(HostKind.Worker, OutOfProcessAdapters());

        Assert.Equal((true, true), Receiving(host));
    }

    [Fact]
    public void A_web_host_with_a_worker_but_the_in_process_adapters_does_not_start()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Build(HostKind.Web, new() { [HostSettings.BackgroundWork] = "Worker" }));

        Assert.Contains("AzureServiceBus", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_worker_host_with_the_in_process_adapters_does_not_start()
    {
        var failure = Assert.Throws<InvalidOperationException>(() => Build(HostKind.Worker, []));

        Assert.Contains("Hangfire", failure.Message, StringComparison.Ordinal);
    }

    private static Dictionary<string, string?> OutOfProcessAdapters(params (string Key, string Value)[] more)
    {
        var settings = new Dictionary<string, string?>
        {
            [HostSettings.MessagingTransport] = "AzureServiceBus",
            [HostSettings.JobsAdapter] = "Hangfire",
            ["Moderato:Messaging:AzureServiceBus:ConnectionStringName"] = "servicebus",
            ["ConnectionStrings:servicebus"] = "Endpoint=sb://localhost;SharedAccessKeyName=RootManageSharedAccessKey;SharedAccessKey=SAS_KEY_VALUE;UseDevelopmentEmulator=true;",
            [$"ConnectionStrings:{HostSettings.JobsConnectionStringName}"] = Unused,
        };
        foreach (var (key, value) in more)
            settings[key] = value;
        return settings;
    }

    private static IHost Build(HostKind kind, Dictionary<string, string?> settings)
    {
        var builder = Microsoft.Extensions.Hosting.Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings { EnvironmentName = "Testing" });
        builder.Configuration.AddInMemoryCollection(settings);
        builder.AddAppComposition(kind);
        return builder.Build();
    }

    private static (bool IsReceivingEnabled, bool IsServerEnabled) Receiving(IHost host) =>
        (host.Services.GetRequiredService<IOptions<AzureServiceBusOptions>>().Value.IsReceivingEnabled,
         host.Services.GetRequiredService<HangfireJobsOptions>().IsServerEnabled);
}
