namespace Moderato.Idempotency.Abstractions;

/// <summary>A stored response, replayed for a repeated request.</summary>
/// <param name="StatusCode">The status.</param>
/// <param name="Headers">The replayed headers (<c>IdempotencyOptions.ReplayedHeaders</c> of
/// <c>Moderato.Idempotency.AspNetCore</c>), one value each, case-insensitive names.</param>
/// <param name="Body">The body bytes.</param>
public sealed record IdempotentResponse(
    int StatusCode,
    IReadOnlyDictionary<string, string> Headers,
    ReadOnlyMemory<byte> Body);
