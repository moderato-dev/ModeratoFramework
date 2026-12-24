using System.Data.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using OpenIddict.EntityFrameworkCore.Models;

namespace Moderato.Modules.AuthorizationServer.Tests;

// Does something once, right after the first client is removed.
internal sealed class AfterRemovingAClient : SaveChangesInterceptor, IDbTransactionInterceptor
{
    private bool _isRemoving;

    public Func<Task>? Act { get; set; }

    public bool HasActed { get; private set; }

    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
        DbContextEventData eventData,
        InterceptionResult<int> result,
        CancellationToken cancellationToken = default)
    {
        _isRemoving |= eventData.Context!.ChangeTracker.Entries<OpenIddictEntityFrameworkCoreApplication<Guid>>()
            .Any(client => client.State == EntityState.Deleted);
        return ValueTask.FromResult(result);
    }

    // Not the async one: OpenIddict commits synchronously.
    public void TransactionCommitted(DbTransaction transaction, TransactionEndEventData eventData)
    {
        if (!_isRemoving || HasActed || Act is null)
            return;

        HasActed = true;
        Task.Run(Act).GetAwaiter().GetResult();
    }
}
