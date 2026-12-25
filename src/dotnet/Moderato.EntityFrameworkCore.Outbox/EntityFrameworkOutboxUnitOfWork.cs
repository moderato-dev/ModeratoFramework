using Microsoft.EntityFrameworkCore;
using Moderato.Messaging;

namespace Moderato.EntityFrameworkCore.Outbox;

internal sealed class EntityFrameworkOutboxUnitOfWork(
    DbContext db
) : IOutboxUnitOfWork
{
    public async Task SaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            db.ChangeTracker.Clear();
            throw;
        }
    }
}
