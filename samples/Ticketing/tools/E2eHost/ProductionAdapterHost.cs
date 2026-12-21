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

/// <summary>
/// Ticketing.Host in Development (the fake identity provider and PSP stay allowed) with the production adapters in
/// place of the in-process ones it chooses there: Azure Service Bus and Hangfire on the real clock. Settings come from
/// the environment, as for dotnet run.
/// </summary>
/// <param name="serviceBusConnectionString">The emulator's connection string.</param>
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
                .ReplaceModeratoJobsAdapter(jobs => jobs.UseHangfire(HostSettings.JobsConnectionStringName)));
    }
}
