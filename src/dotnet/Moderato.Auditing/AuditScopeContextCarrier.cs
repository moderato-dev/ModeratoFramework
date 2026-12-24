using System.Text.Json;
using Moderato.Auditing.Primitives;
using Moderato.Context;

namespace Moderato.Auditing;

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
            if (scope.Category != AuditCategory.Change)
                headers[ContextHeaders.AuditScopeCategory] = scope.Category.ToString();
            if (scope.Extensions.Count > 0)
            {
                headers[ContextHeaders.AuditScopeExtensions] = JsonSerializer.Serialize(
                    scope.Extensions.ToDictionary(entry => entry.Key, entry => AuditWireValue.From(entry.Value)));
            }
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

        return scopes.BeginChildOf(AuditScopeId.Parse(id, null), key, Category(headers), Extensions(headers));
    }

    private static AuditCategory Category(IReadOnlyDictionary<string, string> headers) =>
        !headers.TryGetValue(ContextHeaders.AuditScopeCategory, out var name) ? AuditCategory.Change
        : Enum.TryParse<AuditCategory>(name, out var category) && Enum.IsDefined(category) ? category
        : throw new FormatException($"Header '{ContextHeaders.AuditScopeCategory}' is not an audit category.");

    private static Dictionary<string, AuditValue>? Extensions(IReadOnlyDictionary<string, string> headers)
    {
        if (!headers.TryGetValue(ContextHeaders.AuditScopeExtensions, out var json))
            return null;

        try
        {
            return JsonSerializer.Deserialize<Dictionary<string, AuditWireValue>>(json)?.ToDictionary(
                entry => entry.Key,
                entry => entry.Value.ToAuditValue());
        }
        catch (JsonException exception)
        {
            throw new FormatException($"Header '{ContextHeaders.AuditScopeExtensions}' is not readable.", exception);
        }
    }

    private sealed class NoUndo : IDisposable
    {
        public void Dispose()
        {
        }
    }
}
