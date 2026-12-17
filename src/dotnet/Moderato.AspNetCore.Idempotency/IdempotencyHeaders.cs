namespace Moderato.AspNetCore.Idempotency;

/// <summary>The headers of idempotent requests.</summary>
public static class IdempotencyHeaders
{
    /// <summary>The request header with the client's key (IETF draft <c>httpapi-idempotency-key-header</c>).</summary>
    public const string Key = "Idempotency-Key";

    /// <summary>Response header <c>true</c> on a replayed response.</summary>
    public const string Replayed = "Idempotent-Replayed";
}
