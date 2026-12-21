using System.Diagnostics.CodeAnalysis;

namespace Moderato.EntityFrameworkCore.Idempotency;

/// <summary>
/// One idempotency record (table <c>IdempotencyRecords</c>). Inserted pending (no response) in the request's
/// transaction and completed before the commit, so a committed row always has a response.
/// </summary>
[SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Materialized by EF Core; rows are inserted with SQL (the claim needs its own error handling).")]
internal sealed class IdempotencyRecordRow
{
    /// <summary>The scoped key's storage key (<c>IdempotencyKey.Id</c>, 64 hex).</summary>
    public string Id { get; set; } = string.Empty;

    public string? TenantId { get; set; }

    public string? UserId { get; set; }

    public string Endpoint { get; set; } = string.Empty;

    /// <summary>The <c>Idempotency-Key</c> header value.</summary>
    public string IdempotencyKey { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }

    public int? StatusCode { get; set; }

    /// <summary>The replayed headers as a JSON object.</summary>
    public string? ResponseHeaders { get; set; }

    public byte[]? ResponseBody { get; set; }
}
