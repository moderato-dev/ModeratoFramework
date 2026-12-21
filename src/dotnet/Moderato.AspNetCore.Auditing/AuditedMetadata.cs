namespace Moderato.AspNetCore.Auditing;

/// <summary>
/// Endpoint metadata of <c>.Audited(...)</c> / <c>.AuditedRead(...)</c>: the business action the endpoint is audited as. For
/// convention tests ("every write endpoint is audited") and documentation.
/// </summary>
/// <param name="key">The audit key, <c>audit.&lt;area&gt;.&lt;action&gt;</c>.</param>
/// <param name="isRead">Whether it audits a read (only when the policy level is <c>Reads</c>).</param>
public sealed class AuditedMetadata(
    string key,
    bool isRead
)
{
    /// <summary>The audit key.</summary>
    public string Key { get; } = key;

    /// <summary>Whether it audits a read.</summary>
    public bool IsRead { get; } = isRead;
}
