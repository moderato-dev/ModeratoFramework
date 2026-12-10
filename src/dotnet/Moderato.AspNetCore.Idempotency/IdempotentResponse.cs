namespace Moderato.AspNetCore.Idempotency;

/// <summary>A stored response, replayed for a repeated request.</summary>
/// <param name="StatusCode">The status.</param>
/// <param name="Headers">The replayed headers (<see cref="IdempotencyOptions.ReplayedHeaders"/>), one value each, case-insensitive names.</param>
/// <param name="Body">The body bytes.</param>
public sealed record IdempotentResponse(int StatusCode, IReadOnlyDictionary<string, string> Headers, ReadOnlyMemory<byte> Body);
