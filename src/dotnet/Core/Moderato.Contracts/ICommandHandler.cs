namespace Moderato.Contracts;

/// <summary>A use case that writes: one save per call (ADR-0021).</summary>
/// <typeparam name="TCommand">The request itself, or a record that adds the ID and the expected version.</typeparam>
/// <typeparam name="TResult">The outcome, for example <c>Result&lt;CancelOrderError&gt;</c>.</typeparam>
public interface ICommandHandler<in TCommand, TResult>
{
    /// <summary>Carries out the command.</summary>
    /// <param name="command">What to change.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns>The outcome.</returns>
    Task<TResult> HandleAsync(TCommand command, CancellationToken cancellationToken);
}
