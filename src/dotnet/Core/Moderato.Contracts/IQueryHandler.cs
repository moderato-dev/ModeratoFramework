namespace Moderato.Contracts;

/// <summary>A use case that reads. Another module injects this interface for a query in the owner's
/// <c>Application.Contracts</c>; inside the module, inject the handler class.</summary>
/// <typeparam name="TQuery">The query.</typeparam>
/// <typeparam name="TResult">The answer.</typeparam>
public interface IQueryHandler<in TQuery, TResult>
    where TQuery : IQuery<TResult>
{
    /// <summary>Answers the query; no data of the module changes.</summary>
    /// <param name="query">What to read.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The answer.</returns>
    Task<TResult> HandleAsync(TQuery query, CancellationToken cancellationToken);
}
