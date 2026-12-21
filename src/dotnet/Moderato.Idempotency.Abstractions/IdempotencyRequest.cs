namespace Moderato.Idempotency.Abstractions;

/// <summary>A request that claims a key.</summary>
/// <param name="Key">The key in its scope.</param>
/// <param name="RequestHash">Lowercase hex SHA-256 of method, path with query, and body: same key + other hash = reused
/// key.</param>
/// <param name="ExpiresAt">From then on the record counts as absent (first request + retention).</param>
public sealed record IdempotencyRequest(IdempotencyKey Key, string RequestHash, DateTimeOffset ExpiresAt);
