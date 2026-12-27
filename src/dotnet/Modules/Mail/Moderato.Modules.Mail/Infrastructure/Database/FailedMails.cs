using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying;
using Moderato.Jobs.Abstractions;
using Moderato.Modules.Mail.Application;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Mail.Infrastructure.Database;

internal sealed class FailedMails(
    MailDbContext db,
    IJobScheduler jobs,
    TimeProvider time,
    ITenantContext? tenant
) : IFailedMails,
    IFailedMailStore
{
    public async Task<PagedResult<FailedMailItem>> ListAsync(
        PageRequest page,
        CancellationToken cancellationToken) =>
        await Visible()
            .OrderByDescending(f => f.FailedAt)
            .ThenBy(f => f.Id)
            .ToPagedResultAsync(
                page,
                f => new FailedMailItem { Id = f.Id, Template = f.Template, FailedAt = f.FailedAt, Error = f.Error },
                cancellationToken)
            .ConfigureAwait(false);

    public async Task<bool> SendAgainAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await Visible().SingleOrDefaultAsync(f => f.Id == id, cancellationToken).ConfigureAwait(false);
        if (row is null)
            return false;

        await jobs.EnqueueAsync(new SendMailArgs(row.Payload), JobOptions.Default, cancellationToken)
            .ConfigureAwait(false);
        db.FailedMails.Remove(row);
        await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        return true;
    }

    public async Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken) =>
        await Visible().Where(f => f.Id == id).ExecuteDeleteAsync(cancellationToken).ConfigureAwait(false) > 0;

    public async Task AddAsync(string template, string error, Guid? tenantId, string payload, CancellationToken ct)
    {
        db.FailedMails.Add(new FailedMailRow
        {
            Id = Guid.NewGuid(),
            Template = template,
            Error = error,
            TenantId = tenantId,
            Payload = payload,
            FailedAt = time.GetUtcNow(),
        });
        await db.SaveChangesAsync(ct).ConfigureAwait(false);
    }

    public async Task<int> RemoveOlderThanAsync(TimeSpan retention, CancellationToken cancellationToken)
    {
        var limit = time.GetUtcNow() - retention;
        return await db.FailedMails.Where(f => f.FailedAt < limit)
            .ExecuteDeleteAsync(cancellationToken)
            .ConfigureAwait(false);
    }

    private IQueryable<FailedMailRow> Visible()
    {
        var current = tenant?.TenantId?.Value;
        return db.FailedMails.Where(f => f.TenantId == current);
    }
}
