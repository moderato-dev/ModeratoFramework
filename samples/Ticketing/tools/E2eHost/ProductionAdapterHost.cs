using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Ticketing.Host;

namespace E2eHost;

internal sealed class ProductionAdapterHost(
    string serviceBusConnectionString
) : WebApplicationFactory<Program>
{
    private const string ServiceBusConnectionStringName = "servicebus";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder
            .UseEnvironment("Development")
            .UseSetting(
                ConfigurationPath.Combine(HostSettings.ConnectionStringsSection, ServiceBusConnectionStringName),
                serviceBusConnectionString)
            .UseSetting(
                ConfigurationPath.Combine(
                    AzureServiceBusOptions.SectionName,
                    nameof(AzureServiceBusOptions.ConnectionStringName)),
                ServiceBusConnectionStringName)
            .ConfigureTestServices(services => services
                .ReplaceModeratoMessagingTransport(messaging => messaging.UseAzureServiceBus())
                .ReplaceModeratoJobsAdapter(jobs => jobs.UseHangfire(
                    HostSettings.JobsConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName)));
    }
}
