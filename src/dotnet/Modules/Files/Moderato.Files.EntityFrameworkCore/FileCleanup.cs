using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files.EntityFrameworkCore;

internal sealed class FileCleanup(
    string module,
    IServiceScopeFactory scopes,
    ITenantCatalog? tenants
) : IFileCleanup
{
    [SuppressMessage("Design", "CA1031", Justification = "One failing tenant does not stop the others; rethrown.")]
    public async Task<FileCleanupResult> CleanUpAsync(CancellationToken cancellationToken)
    {
        // Null: the files of the host itself, or of an app without tenants.
        List<TenantId?> scopesToClean = [null];
        if (tenants is not null)
        {
            var all = await tenants.GetAllAsync(cancellationToken).ConfigureAwait(false);
            scopesToClean.AddRange(all.Select(tenant => (TenantId?)tenant.Id));
        }

        var total = new FileCleanupResult(0, 0, 0, 0);
        var failures = new List<Exception>();
        foreach (var tenantId in scopesToClean)
        {
            try
            {
                var cleaned = await CleanUpAsync(tenantId, cancellationToken).ConfigureAwait(false);
                total = new FileCleanupResult(
                    total.NotPickedUp + cleaned.NotPickedUp,
                    total.ContentWithoutRecord + cleaned.ContentWithoutRecord,
                    total.RecordsWithoutContent + cleaned.RecordsWithoutContent,
                    total.Evidence + cleaned.Evidence);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                failures.Add(exception);
            }
        }

        return failures.Count == 0
            ? total
            : throw new AggregateException("The files of some tenants are not cleaned up.", failures);
    }

    private async Task<FileCleanupResult> CleanUpAsync(TenantId? tenantId, CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            if (tenantId is { } tenant)
                scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(tenant);

            return await scope.ServiceProvider.GetRequiredKeyedService<TenantFileCleanup>(module)
                .CleanUpAsync(cancellationToken).ConfigureAwait(false);
        }
    }
}
