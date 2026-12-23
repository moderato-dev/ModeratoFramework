using System.Diagnostics.CodeAnalysis;

namespace Moderato.EntityFrameworkCore.Idempotency;

// Inserted pending and completed in one transaction: a committed row always has a response.
[SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Materialized by EF Core; rows are inserted with SQL (the claim needs its own error handling).")]
internal sealed class IdempotencyRecordRow
{
    public string Id { get; set; } = string.Empty;

    public string? TenantId { get; set; }

    public string? UserId { get; set; }

    public string Endpoint { get; set; } = string.Empty;

    public string IdempotencyKey { get; set; } = string.Empty;

    public string RequestHash { get; set; } = string.Empty;

    public DateTimeOffset ExpiresAt { get; set; }

    public int? StatusCode { get; set; }

    public string? ResponseHeaders { get; set; }

    public byte[]? ResponseBody { get; set; }
}
