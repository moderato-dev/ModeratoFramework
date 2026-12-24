using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Moderato.Modules.Identity.Tests;

public enum FailingStep
{
    Save,
    Commit,
}

// A TimeoutException: the retrying strategy of SQL Server counts it as transient.
internal sealed class FailsOnce(
    FailingStep step
) : DbCommandInterceptor,
    IDbTransactionInterceptor
{
    private int _armed;

    public void Arm() => _armed = 1;

    public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(
        DbCommand command,
        CommandEventData eventData,
        InterceptionResult<DbDataReader> result,
        CancellationToken cancellationToken = default)
    {
        if (eventData.CommandSource == CommandSource.SaveChanges)
            FailAt(FailingStep.Save);

        return ValueTask.FromResult(result);
    }

    public ValueTask<InterceptionResult> TransactionCommittingAsync(
        DbTransaction transaction,
        TransactionEventData eventData,
        InterceptionResult result,
        CancellationToken cancellationToken = default)
    {
        FailAt(FailingStep.Commit);
        return ValueTask.FromResult(result);
    }

    private void FailAt(FailingStep current)
    {
        if (current == step && Interlocked.Exchange(ref _armed, 0) == 1)
            throw new TimeoutException($"The {current} timed out.");
    }
}
