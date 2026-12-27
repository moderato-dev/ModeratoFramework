using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Moderato.Jobs.Abstractions;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Jobs;

// Recurring IDs of other modules are left alone: hosts that share storage do not remove each other's jobs.
internal sealed class RecurringJobsSynchronizer(
    JobRegistry registry,
    IRecurringJobs recurring,
    IRecurringJobBackend backend,
    IServiceProviderIsService services,
    ILogger logger
) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (registry.Recurring.FirstOrDefault(r => r.Scope == RecurringScope.PerTenant) is { } perTenant
            && !services.IsService(typeof(ITenantCatalog)))
        {
            throw new InvalidOperationException(
                $"Recurring job '{perTenant.Id}' runs per tenant, but no {nameof(ITenantCatalog)} is registered "
                + "(AddModeratoMultiTenancy(configuration) or a tenant module).");
        }

        var declared = registry.Recurring.Select(r => r.Id).ToHashSet(StringComparer.Ordinal);
        foreach (var id in await backend.GetIdsAsync(cancellationToken))
        {
            if (!declared.Contains(id) && registry.ModuleNames.Contains(JobNames.ModuleOf(id)))
            {
                await recurring.RemoveAsync(id, cancellationToken);
                JobsLog.RecurringJobRemoved(logger, id);
            }
        }

        foreach (var declaration in registry.Recurring)
        {
            await declaration.ApplyAsync(recurring, cancellationToken);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
