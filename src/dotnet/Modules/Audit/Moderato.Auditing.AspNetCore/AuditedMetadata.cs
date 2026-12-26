using Moderato.Auditing.Primitives;

namespace Moderato.Auditing.AspNetCore;

/// <summary>Endpoint metadata of <c>.Audited(...)</c> / <c>.AuditedRead(...)</c>: the business action the endpoint is
/// audited as. For convention tests ("every write endpoint is audited") and documentation.</summary>
/// <param name="key">The audit key, <c>audit.&lt;area&gt;.&lt;action&gt;</c>.</param>
/// <param name="category">The category; <see cref="AuditCategory.Read"/> only audits at policy level
/// <c>Reads</c>.</param>
public sealed class AuditedMetadata(
    string key,
    AuditCategory category
)
{
    /// <summary>The audit key.</summary>
    public string Key { get; } = key;

    /// <summary>The category of the scope.</summary>
    public AuditCategory Category { get; } = category;

    /// <summary>Whether it audits a read.</summary>
    public bool IsRead => Category == AuditCategory.Read;
}
