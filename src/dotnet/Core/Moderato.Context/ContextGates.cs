using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Context;

/// <summary>Asks the registered <see cref="IContextGate"/>s; for the runtimes that carry out captured work.</summary>
public static class ContextGates
{
    /// <summary>How long work waits before its gates are asked again: 1 minute.</summary>
    public static TimeSpan RecheckDelay { get; } = TimeSpan.FromMinutes(1);

    /// <summary>Whether every gate lets the work run now; no gates: always.</summary>
    /// <param name="scope">The services of the current DI scope.</param>
    /// <param name="headers">The captured headers.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    public static async ValueTask<bool> AreContextGatesOpenAsync(
        this IServiceProvider scope,
        IReadOnlyDictionary<string, string> headers,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(scope);
        ArgumentNullException.ThrowIfNull(headers);

        foreach (var gate in scope.GetServices<IContextGate>())
        {
            if (!await gate.IsOpenAsync(headers, cancellationToken).ConfigureAwait(false))
                return false;
        }

        return true;
    }
}
