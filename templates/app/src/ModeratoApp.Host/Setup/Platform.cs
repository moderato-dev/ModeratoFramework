#if (authLocal)
using Azure.Identity;
#endif
#if (bySession && bff)
using Moderato.AspNetCore.Bff;
#endif
#if (hangfire || serviceBus)
using Moderato.AspNetCore.OpenApi;
#endif
using Moderato.Hosting;
using Moderato.Jobs;
#if (hangfire)
using Moderato.Jobs.Hangfire;
#endif
using Moderato.Jobs.InMemory;
using Moderato.Messaging;
#if (serviceBus)
using Moderato.Messaging.AzureServiceBus;
#endif
using Moderato.Messaging.InProcess;
#if (!singleTenant)
using Moderato.MultiTenancy.AspNetCore;
#endif

namespace ModeratoApp.Host.Setup;

public static class Platform
{
    private static readonly string BackgroundWorkKey = ConfigurationPath.Combine(
        WebHostOptions.Section,
        nameof(WebHostOptions.BackgroundWork));

    public static IHostApplicationBuilder AddPlatform(this IHostApplicationBuilder builder)
    {
#if (authLocal)
        // In Azure the secrets come from Key Vault: secret A--B is the setting A:B.
        if (builder.Configuration[HostSettings.KeyVaultUriKey] is { Length: > 0 } vault)
            builder.Configuration.AddAzureKeyVault(
                new Uri(vault),
                new ManagedIdentityCredential(ManagedIdentityId.SystemAssigned));

#endif
        builder.AddModeratoDefaults(HostSettings.Cultures);
        // Each server counts the calls for itself. One count over all servers: limits.CountWith(...) with your own
        // counter.
        builder.AddModeratoRateLimits(limits => limits.CountPerServer());
        builder.Services.AddOptions<WebHostOptions>().BindConfiguration(WebHostOptions.Section).ValidateOnStart();
#if (!singleTenant)
        // How a request names its tenant (ADR-0064): one or more. Two that disagree are refused.
        builder.AddModeratoMultiTenancy(tenants =>
        {
#if (byPath)
            tenants.UsePath("/t/{tenant}");
#endif
#if (bySubdomain)
            tenants.UseSubdomain("localhost", "example.com");   // your domain instead of example.com
#endif
#if (byHeader)
            tenants.UseHeader();
#endif
#if (bySession && bff)
            tenants.UseSessionChoice();
#endif
#if (byClaim)
            tenants.UseClaim();
#endif
        });
#endif
        builder.AddMessagingAndJobs();
        return builder.AddModeratoFrontend();
    }

    public static IHostApplicationBuilder AddMessagingAndJobs(this IHostApplicationBuilder builder)
    {
        var host = WebHostOptions.Read(builder.Configuration);
        var hasWorker = host.BackgroundWork == BackgroundWork.Worker;
#if (hangfire || serviceBus)
        // No cloud services in Development, Testing and the build-time OpenAPI run; a test that needs the production
        // adapters swaps them in its fixture (ReplaceModeratoJobsAdapter, ReplaceModeratoMessagingTransport).
        var isLocal = builder.Environment.IsDevelopment()
            || builder.Environment.IsEnvironment("Testing")
            || BuildTimeDocument.IsGenerating;
#endif
#if (hangfire && serviceBus)
        if (hasWorker && isLocal && !BuildTimeDocument.IsGenerating)
        {
            throw new InvalidOperationException(
                $"{BackgroundWorkKey} = {BackgroundWork.Worker} needs Azure Service Bus and Hangfire; "
                + $"{builder.Environment.EnvironmentName} runs the in-process adapters, which cannot cross processes.");
        }
#else
        if (hasWorker)
        {
            throw new InvalidOperationException(
                $"{BackgroundWorkKey} = {BackgroundWork.Worker} needs Azure Service Bus and Hangfire (dotnet new "
                + "moderato-app --worker): the in-process adapters cannot cross processes.");
        }
#endif

        // Messaging and jobs: the adapters are chosen here, in code; with a worker host this host only sends and
        // enqueues.
        builder.AddModeratoMessaging(messaging =>
        {
#if (serviceBus)
            if (isLocal)
                messaging.UseInProcess();
            else
                messaging.UseAzureServiceBus(serviceBus => serviceBus.IsReceivingEnabled = !hasWorker);
#else
            messaging.UseInProcess();
#endif
        });
        builder.AddModeratoJobs(jobs =>
        {
#if (hangfire)
            if (isLocal)
                jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
            else
                jobs.UseHangfire(
                    HostSettings.JobsConnectionStringName,
                    hangfire => hangfire.IsServerEnabled = !hasWorker,
                    fallbackName: HostSettings.DefaultConnectionStringName);
#else
            jobs.UseInMemory(inMemory => inMemory.IsWorkerEnabled = host.IsJobsWorkerEnabled);
#endif
        });

        return builder;
    }
}
