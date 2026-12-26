using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Modules.NotificationTemplates.Application;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Results;

namespace Moderato.Modules.NotificationTemplates.Infrastructure.Database;

internal sealed class TemplateTextStore(
    NotificationTemplatesDbContext db
) : ITemplateTextStore
{
    private const int DuplicateIndexKey = 2601;

    public async Task<IReadOnlyList<TemplateTextVersion>> CurrentAsync(
        Guid? tenantId,
        string typeKey,
        string channel,
        string language,
        CancellationToken cancellationToken) =>
        await Current()
            .Where(version => version.TypeKey == typeKey && version.Channel == channel
                && version.Language == language)
            .Where(version => version.TenantId == null || version.TenantId == tenantId)
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public async Task<IReadOnlyList<ChangedText>> ChangedAsync(Guid? tenantId, CancellationToken cancellationToken) =>
        await Current()
            .Where(version => version.TenantId == tenantId && version.Body != null)
            .Select(version => new ChangedText(version.TypeKey, version.Channel, version.Language))
            .ToListAsync(cancellationToken)
            .ConfigureAwait(false);

    public Task<PagedResult<TemplateTextVersion>> VersionsAsync(
        Guid? tenantId,
        string typeKey,
        string channel,
        string language,
        PageRequest page,
        CancellationToken cancellationToken) =>
        db.Versions.AsNoTracking()
            .Where(version => version.TypeKey == typeKey && version.Channel == channel
                && version.Language == language)
            .Where(version => version.TenantId == tenantId)
            .OrderByDescending(version => version.Number)
            .ToPagedResultAsync(page, version => version, cancellationToken);

    public async Task<Result<ConcurrencyConflictError>> AddAsync(
        TemplateTextVersion version,
        CancellationToken cancellationToken)
    {
        db.Versions.Add(version);
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
            return new Success();
        }
        catch (DbUpdateException exception)
            when (exception.InnerException is SqlException { Number: DuplicateIndexKey })
        {
            // What failed must not be saved again by the next call in this scope.
            db.ChangeTracker.Clear();
            return new ConcurrencyConflictError();
        }
    }

    public Task SaveAsync(CancellationToken cancellationToken) => db.SaveChangesAsync(cancellationToken);

    private IQueryable<TemplateTextVersion> Current() =>
        db.Versions.AsNoTracking().Where(version => !db.Versions.Any(
            newer => newer.TypeKey == version.TypeKey && newer.Channel == version.Channel
                && newer.Language == version.Language
                && newer.TenantId == version.TenantId && newer.Number > version.Number));
}
