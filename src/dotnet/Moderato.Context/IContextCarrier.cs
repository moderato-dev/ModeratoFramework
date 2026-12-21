using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context;

/// <summary>
/// Carries one concern of the ambient context (trace, culture, user, tenant, audit scope) across a hop where the DI
/// scope ends: an outbox message, a job, an outbound call. One carrier per concern, registered with
/// <see cref="ContextServiceCollectionExtensions.AddContextCarrier{TCarrier}(IServiceCollection)"/>;
/// <see cref="IContextPropagator"/> runs them all.
/// </summary>
public interface IContextCarrier
{
    /// <summary>
    /// Writes this concern into the headers. Called where the work is scheduled or published, in the scheduling scope.
    /// </summary>
    /// <param name="headers">The headers to add to; leave them untouched when there is nothing to carry.</param>
    void Capture(IDictionary<string, string> headers);

    /// <summary>
    /// Restores this concern. Called in the new DI scope before the handler runs; ambient state (culture, activity,
    /// AsyncLocal) is set on the calling flow, scoped state is set on <paramref name="scope"/>.
    /// </summary>
    /// <param name="headers">The captured headers; a missing header means there was nothing to carry.</param>
    /// <param name="scope">The service provider of the new scope.</param>
    /// <returns>Undoes the restore when disposed (after the handler).</returns>
    IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope);
}
