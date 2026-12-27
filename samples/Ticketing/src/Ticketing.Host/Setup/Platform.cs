using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Venues;
using Moderato.AspNetCore.OpenApi;
using Moderato.Hosting;
using Moderato.Jobs;
using Moderato.Jobs.Hangfire;
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
using Moderato.Messaging.AzureServiceBus;
using Moderato.Messaging.InProcess;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.Units.AspNetCore;

namespace Ticketing.Host.Setup;

public static class Platform
{
    public static IHostApplicationBuilder AddPlatform(this IHostApplicationBuilder builder)
    {
        builder.AddModeratoDefaults(HostSettings.Cultures);
        builder.AddModeratoRateLimits(limits => limits.CountPerServer());
        builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
        builder.AddModeratoMultiTenancy(tenants => tenants.UseClaim());
        // A venue is the one unit type: /v/city-theatre/...; the breadcrumb lists the venues a user may read.
        builder.AddModeratoUnits(units => units
            .UsePath<Venue>("/v/{venue}")
            .ListWith<Venue>(CatalogPermissions.Read));
        builder.AddMessagingAndJobs();
        return builder.AddModeratoFrontend();
    }

    public static IHostApplicationBuilder AddMessagingAndJobs(this IHostApplicationBuilder builder)
    {
        var host = WebHostOptions.Read(builder.Configuration);

        // No cloud services in Development, Testing and the build-time OpenAPI run; a test that needs the production
        // adapters swaps them in its fixture (ReplaceModeratoJobsAdapter, ReplaceModeratoMessagingTransport).
        var isLocal = builder.Environment.IsDevelopment() || builder.Environment.IsEnvironment(
            "Testing") || BuildTimeDocument.IsGenerating;
        builder.AddModeratoMessaging(messaging =>
        {
            if (isLocal)
                messaging.UseInProcess();
            else
                messaging.UseAzureServiceBus();
        });
        builder.AddModeratoJobs(jobs =>
        {
            if (isLocal)
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
            else
                jobs.UseHangfire(
                    HostSettings.JobsConnectionStringName,
                    fallbackName: HostSettings.DefaultConnectionStringName);
        });

        return builder;
    }
}
