namespace Moderato.Messaging;

/// <summary>Commits the unit of work of one module's outbox, registered keyed by module name next to its
/// <see cref="IOutboxStore"/>. For framework code that publishes outside a handler of that module, such as the mail
/// channel of notifications; a module's own code saves its DbContext.</summary>
public interface IOutboxUnitOfWork
{
    /// <summary>Commits what was staged. When it fails nothing stays staged for a later save.</summary>
    /// <param name="cancellationToken">Cancels the save.</param>
    /// <returns>A task that completes when the messages are stored.</returns>
    Task SaveAsync(CancellationToken cancellationToken);
}
