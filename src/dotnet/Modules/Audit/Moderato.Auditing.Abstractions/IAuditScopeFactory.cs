using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.Abstractions;

/// <summary>Begins audit scopes: a command handler does so before it saves.</summary>
public interface IAuditScopeFactory
{
    /// <summary>The innermost open scope, e.g. to <see cref="IAuditScope.Extend"/> the one of the caller;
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

    /// <summary>The same, for a change: <c>audits.Begin("audit.halls.created", ("hallName", hall.Name.Value))</c>.
    /// </summary>
    /// <param name="key">The business action (<c>audit.&lt;area&gt;.&lt;action&gt;</c>).</param>
    /// <param name="values">What its text uses, from loaded and checked objects. Never personal data.</param>
    IAuditScope Begin(string key, params ReadOnlySpan<(string Name, AuditValue Value)> values)
    {
        var parameters = new Dictionary<string, AuditValue>(StringComparer.Ordinal);
        foreach (var (name, value) in values)
            parameters.Add(name, value);

        return Begin(key, parameters, AuditCategory.Change);
    }
}
