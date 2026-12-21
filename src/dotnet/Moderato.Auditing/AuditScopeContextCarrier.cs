using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.Auditing;

/// <summary>
/// Carries the current audit scope (<see cref="ContextHeaders.AuditScopeId"/>,
/// <see cref="ContextHeaders.AuditScopeKey"/>); restores a child scope with the same key, so the work done for a
/// message or job belongs to the action that caused it.
/// </summary>
internal sealed class AuditScopeContextCarrier(
    AmbientAuditScopes scopes
) : IContextCarrier
{
    private static readonly NoUndo Nothing = new();

    public void Capture(IDictionary<string, string> headers)
    {
        if (scopes.Current is { } scope)
        {
            headers[ContextHeaders.AuditScopeId] = scope.Id.ToString();
            headers[ContextHeaders.AuditScopeKey] = scope.Key;
        }
    }

    public IDisposable Restore(IReadOnlyDictionary<string, string> headers, IServiceProvider scope)
    {
        if (!headers.TryGetValue(ContextHeaders.AuditScopeId, out var id))
        {
            return Nothing;
        }

        if (!headers.TryGetValue(ContextHeaders.AuditScopeKey, out var key) || !AmbientAuditScopes.IsKey(key))
        {
            throw new FormatException($"Header '{ContextHeaders.AuditScopeKey}' is missing or not an audit key.");
        }

        return scopes.BeginChildOf(AuditScopeId.Parse(id, null), key);
    }

    private sealed class NoUndo : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
