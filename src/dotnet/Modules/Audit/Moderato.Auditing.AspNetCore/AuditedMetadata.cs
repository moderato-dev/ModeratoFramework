namespace Moderato.Auditing.AspNetCore;

/// <summary>Endpoint metadata of <c>.AuditedRead(...)</c>: the business action the read is audited as. For convention
/// tests and documentation.</summary>
/// <param name="key">The audit key, <c>audit.&lt;area&gt;.&lt;action&gt;</c>.</param>
public sealed class AuditedMetadata(
    string key
)
{
    /// <summary>The audit key.</summary>
    public string Key { get; } = key;
}
