using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
#if (serviceBus)
using Microsoft.Extensions.Configuration;
#endif
#if (hangfire)
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
#endif
#if (serviceBus)
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
#endif
#if (hangfire || serviceBus)
using ModeratoApp.Host;
#endif

namespace E2eHost;

#if (serviceBus)
internal sealed class ProductionAdapterHost(
    string serviceBusConnectionString
) : WebApplicationFactory<Program>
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
            .UseSetting(
                ConfigurationPath.Combine(HostSettings.ConnectionStringsSection, ServiceBusConnectionStringName),
                serviceBusConnectionString)
            .UseSetting(
                ConfigurationPath.Combine(
                    AzureServiceBusOptions.SectionName,
                    nameof(AzureServiceBusOptions.ConnectionStringName)),
                ServiceBusConnectionStringName)
            .ConfigureTestServices(services =>
                services.ReplaceModeratoMessagingTransport(messaging => messaging.UseAzureServiceBus()));
#endif
#if (hangfire)
        builder.ConfigureTestServices(services =>
            services.ReplaceModeratoJobsAdapter(jobs => jobs.UseHangfire(
                HostSettings.JobsConnectionStringName,
                fallbackName: HostSettings.DefaultConnectionStringName)));
#endif
    }
}
