namespace Moderato.Context;

/// <summary>
/// Captures and restores the whole ambient context with every registered <see cref="IContextCarrier"/>, in registration
/// order. Used by messaging, jobs and HTTP; resolve it from the DI scope whose context is captured or restored.
/// </summary>
public interface IContextPropagator
{
    /// <summary>Captures the context of the current scope.</summary>
    /// <returns>The headers to store with the message, job or call.</returns>
    IReadOnlyDictionary<string, string> Capture();

    /// <summary>
    /// Restores the captured context in a new scope, before the handler runs. When a carrier fails, the carriers
    /// restored before it are undone and the exception is rethrown.
    /// </summary>
    /// <param name="headers">The headers from <see cref="Capture"/>.</param>
    /// <param name="scope">The service provider of the new scope.</param>
    /// <returns>Undoes every restore, in reverse order, when disposed after the handler.</returns>
    IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope);
}
