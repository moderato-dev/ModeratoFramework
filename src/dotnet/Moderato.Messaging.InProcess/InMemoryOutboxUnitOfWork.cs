namespace Moderato.Messaging.InProcess;

// InMemoryOutboxStore stores at Append: there is nothing left to commit.
internal sealed class InMemoryOutboxUnitOfWork : IOutboxUnitOfWork
{
    public Task SaveAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
