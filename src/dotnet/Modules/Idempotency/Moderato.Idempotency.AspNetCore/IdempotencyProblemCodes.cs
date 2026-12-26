namespace Moderato.Idempotency.AspNetCore;

/// <summary>The <c>code</c> of the Problem Details this package answers with (translation keys).</summary>
public static class IdempotencyProblemCodes
{
    /// <summary>400: the endpoint requires <c>Idempotency-Key</c> and the request has none.</summary>
    public const string KeyMissing = "idempotency.key-missing";

    /// <summary>
    /// 400: the key is not a quoted string of 1 to 255 printable ASCII characters, or sent more than once.
    /// </summary>
    public const string KeyInvalid = "idempotency.key-invalid";

    /// <summary>422: the key was used for another request (other body, path or query).</summary>
    public const string KeyReused = "idempotency.key-reused";

    /// <summary>409: a request with this key is still running; retry after <c>Retry-After</c>.</summary>
    public const string InFlight = "idempotency.in-flight";
}
