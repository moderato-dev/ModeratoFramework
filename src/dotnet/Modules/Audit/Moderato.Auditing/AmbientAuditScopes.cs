using System.Collections.Immutable;
using System.Diagnostics;
using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.Auditing;

// AsyncLocal: flows into awaited calls and tasks started inside the scope, not into flows that started before it.
internal sealed class AmbientAuditScopes(
    TimeProvider time
) : IAuditContext,
    IAuditScopeFactory
{
    private const string KeyPrefix = "audit.";

    private readonly AsyncLocal<AuditScope?> _current = new();

    public IAuditScope? Current => _current.Value;

    public IAuditScope Begin(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters = null,
        AuditCategory category = AuditCategory.Change) =>
        Begin(key, parameters, category, _current.Value?.Id, _current.Value?.Extensions);

    public IAuditScope BeginChildOf(
        AuditScopeId parentId,
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters,
        AuditCategory category,
        IReadOnlyDictionary<string, AuditValue>? extensions) =>
        Begin(key, parameters, category, parentId, extensions);

    public static bool IsKey(string? key) =>
        key is not null && key.Length > KeyPrefix.Length && key.StartsWith(KeyPrefix, StringComparison.Ordinal);

    private AuditScope Begin(
        string key,
        IReadOnlyDictionary<string, AuditValue>? parameters,
        AuditCategory category,
        AuditScopeId? parentId,
        IReadOnlyDictionary<string, AuditValue>? extensions)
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

        var scope = new AuditScope(this, _current.Value, AuditScopeId.New(time), parentId, key, category, copy,
            Activity.Current?.TraceId.ToHexString(), extensions);
        _current.Value = scope;
        return scope;
    }

    private sealed class AuditScope(
        AmbientAuditScopes owner,
        AuditScope? previous,
        AuditScopeId id,
        AuditScopeId? parentId,
        string key,
        AuditCategory category,
        IReadOnlyDictionary<string, AuditValue> parameters,
        string? traceId,
        IReadOnlyDictionary<string, AuditValue>? extensions
    ) : IAuditScope
    {
        // Replaced as a whole: parallel work in one scope may read while another adds.
        private ImmutableDictionary<string, AuditValue> _extensions =
            extensions?.ToImmutableDictionary(StringComparer.Ordinal)
            ?? ImmutableDictionary.Create<string, AuditValue>(StringComparer.Ordinal);

        public AuditScopeId Id { get; } = id;

        public AuditScopeId? ParentId { get; } = parentId;

        public string Key { get; } = key;

        public AuditCategory Category { get; } = category;

        public IReadOnlyDictionary<string, AuditValue> Parameters { get; } = parameters;

        public string? TraceId { get; } = traceId;

        public IReadOnlyDictionary<string, AuditValue> Extensions => _extensions;

        public void Extend(string name, AuditValue value)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ImmutableInterlocked.AddOrUpdate(ref _extensions, name, value, (_, _) => value);
        }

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
