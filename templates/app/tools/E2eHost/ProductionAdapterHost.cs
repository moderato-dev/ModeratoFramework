using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
#if (hangfire)
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using ModeratoApp.Host;
#endif
#if (serviceBus)
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
#endif

namespace E2eHost;

/// <summary>
/// ModeratoApp.Host in Development (the fake identity provider stays allowed) with the production adapters in place of the
/// in-process ones it chooses there, on the real clock. Settings come from the environment, as for dotnet run.
/// </summary>
#if (serviceBus)
/// <param name="serviceBusConnectionString">The emulator's connection string.</param>
internal sealed class ProductionAdapterHost(string serviceBusConnectionString) : WebApplicationFactory<Program>
{
    private const string ServiceBusConnectionStringName = "servicebus";
#else
internal sealed class ProductionAdapterHost : WebApplicationFactory<Program>
{
#endif

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Development");
#if (serviceBus)
        builder
            .UseSetting($"ConnectionStrings:{ServiceBusConnectionStringName}", serviceBusConnectionString)
            .UseSetting("Moderato:Messaging:AzureServiceBus:ConnectionStringName", ServiceBusConnectionStringName)
            .ConfigureTestServices(services => services.ReplaceModeratoMessagingTransport(messaging => messaging.UseAzureServiceBus()));
#endif
#if (hangfire)
        builder.ConfigureTestServices(services => services.ReplaceModeratoJobsAdapter(jobs => jobs.UseHangfire(HostSettings.JobsConnectionStringName)));
#endif
    }
}
