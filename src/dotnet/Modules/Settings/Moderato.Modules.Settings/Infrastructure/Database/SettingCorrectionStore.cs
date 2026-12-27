using Microsoft.EntityFrameworkCore;
using Moderato.Modules.Settings.Application;

namespace Moderato.Modules.Settings.Infrastructure.Database;

internal sealed class SettingCorrectionStore(
    SettingsDbContext db,
    TimeProvider time
) : ISettingCorrectionStore
{
    public async Task<IReadOnlyList<PendingCorrection>> FindPendingAsync(CancellationToken cancellationToken) =>
        await db.Corrections.AsNoTracking()
            .Where(row => row.CompletedAt == null)
            .OrderByDescending(row => row.RequestedAt)
            .Select(row => new PendingCorrection(row.Id, row.Key, row.Correction, row.Limit, row.RequestedBy))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task CompleteAsync(string id, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        await db.Corrections.Where(row => row.Id == id && row.CompletedAt == null).ExecuteUpdateAsync(
            row => row.SetProperty(r => r.CompletedAt, now),
            cancellationToken).ConfigureAwait(false);
    }
}
