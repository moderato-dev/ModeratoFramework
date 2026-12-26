using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.EntityFrameworkCore.Files;

internal sealed record DueScan(string Host, Guid? TenantId, Guid FileId);

// The files that wait for a verdict, in every module that keeps records and of every tenant.
internal sealed class FileScans(
    IEnumerable<FilesHost> hosts,
    IServiceScopeFactory scopes,
    TimeProvider time
)
{
    private readonly string[] _modules = [.. hosts.Select(host => host.Module).Distinct()];

    public IReadOnlyList<string> Modules => _modules;

    // Claimed: until the attempt is over no other host takes the same file.
    public async Task<IReadOnlyList<DueScan>> ClaimAsync(
        string module,
        int maximum,
        CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            var rows = scope.ServiceProvider.GetRequiredKeyedService<FileRecords>(module).Db.Set<FileRow>();
            var now = time.GetUtcNow();
            var due = await rows.AsNoTracking()
                .Where(file => file.NextScanAt <= now)
                .OrderBy(file => file.NextScanAt)
                .Take(maximum)
                .ToListAsync(cancellationToken).ConfigureAwait(false);
            var claimed = new List<DueScan>();
            foreach (var file in due)
            {
                var claimedUntil = now + TenantFileScan.AttemptOf(file, now) + TenantFileScan.ClaimMargin;
                var updated = await rows
                    .Where(row => row.Id == file.Id && row.NextScanAt == file.NextScanAt)
                    .ExecuteUpdateAsync(
                        row => row.SetProperty(r => r.NextScanAt, claimedUntil),
                        cancellationToken).ConfigureAwait(false);
                if (updated == 1)
                    claimed.Add(new DueScan(module, file.TenantId, file.Id));
            }

            return claimed;
        }
    }

    public async Task ScanAsync(DueScan scan, CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            if (scan.TenantId is { } tenantId)
                scope.ServiceProvider.GetRequiredService<TenantContextAccessor>().Set(new TenantId(tenantId));

            await scope.ServiceProvider.GetRequiredKeyedService<TenantFileScan>(scan.Host)
                .ScanAsync(scan.FileId, cancellationToken).ConfigureAwait(false);
        }
    }
}
