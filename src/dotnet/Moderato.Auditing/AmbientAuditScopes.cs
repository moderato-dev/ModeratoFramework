using System.Diagnostics;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

/// <summary>
/// The ambient audit scope (singleton): an <see cref="AsyncLocal{T}"/>, so it flows into awaited calls and tasks
/// started inside it, and not into flows that started before it.
/// </summary>
internal sealed class AmbientAuditScopes(
    TimeProvider time
) : IAuditContext,
    IAuditScopeFactory
{
    private const string KeyPrefix = "audit.";

    private readonly AsyncLocal<AuditScope?> _current = new();

    public IAuditScope? Current => _current.Value;

    public IAuditScope Begin(string key, IReadOnlyDictionary<string, AuditValue>? parameters = null) =>
        Begin(key, parameters, _current.Value?.Id);

    /// <summary>Begins a scope whose parent is another flow's scope (a message or job), not the current one.</summary>
    public IAuditScope BeginChildOf(AuditScopeId parentId, string key) => Begin(key, parameters: null, parentId);

    public static bool IsKey(string? key) =>
        key is not null && key.Length > KeyPrefix.Length && key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    private AuditScope Begin(string key, IReadOnlyDictionary<string, AuditValue>? parameters, AuditScopeId? parentId)
    {
        if (!IsKey(key))
        {
            throw new ArgumentException(
                $"'{key}' is not an audit key: it starts with '{KeyPrefix}' (audit.accounts.opened).",
                nameof(key));
        }

        var copy = new Dictionary<string, AuditValue>(StringComparer.Ordinal);
        foreach (var (name, value) in parameters ?? new Dictionary<string, AuditValue>())
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name, nameof(parameters));
            copy.Add(name, value);
        }

        var scope = new AuditScope(this, _current.Value, AuditScopeId.New(time), parentId, key, copy,
            Activity.Current?.TraceId.ToHexString());
        _current.Value = scope;
        return scope;
    }

    private sealed class AuditScope(
        AmbientAuditScopes owner,
        AuditScope? previous,
        AuditScopeId id,
        AuditScopeId? parentId,
        string key,
        IReadOnlyDictionary<string, AuditValue> parameters,
        string? traceId
    ) : IAuditScope
    {
        public AuditScopeId Id { get; } = id;

        public AuditScopeId? ParentId { get; } = parentId;

        public string Key { get; } = key;

        public IReadOnlyDictionary<string, AuditValue> Parameters { get; } = parameters;

        public string? TraceId { get; } = traceId;

        // Like Activity.Stop: only the current scope hands over to the one before it; ending twice changes nothing.
        public void Dispose()
        {
            if (ReferenceEquals(owner._current.Value, this))
            {
                owner._current.Value = previous;
            }
        }
    }
}
