using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Abstractions;

/// <summary>Begins audit scopes: <c>.Audited(...)</c> on an endpoint, or explicitly in a handler.</summary>
public interface IAuditScopeFactory
{
    /// <summary>The innermost open scope, e.g. to <see cref="IAuditScope.Extend"/> the one of <c>.Audited(...)</c>;
    /// <see langword="null"/> outside any scope.</summary>
    IAuditScope? Current { get; }

    /// <summary>Begins a scope and makes it current until it is disposed. Inside another scope it becomes a child of
    /// that scope (synchronous cross-module call).</summary>
    /// <returns>The scope; dispose it to end it.</returns>
    /// <exception cref="ArgumentException"><paramref name="key"/> does not start with <c>audit.</c>, or a parameter
    /// name is empty.</exception>
    IAuditScope Begin(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters = null,
        AuditCategory category = AuditCategory.Change);
}
