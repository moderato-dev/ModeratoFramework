namespace Moderato.Auditing.Primitives;

/// <summary>The child row of an aggregate a field change is about (an order line).</summary>
/// <param name="Id">The ID of the row within its aggregate; of a row in a row <c>&lt;parent&gt;/&lt;own&gt;</c>.
/// <see langword="null"/> when the audit policy leaves the key out.</param>
/// <param name="Action">What happened to the row: created, changed or deleted.</param>
public sealed record AuditChildRow(string? Id, AuditAction Action);
