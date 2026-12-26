using System.Globalization;
using Moderato.AspNetCore.Endpoints;
using Moderato.Idempotency.Abstractions;

namespace Moderato.AspNetCore.Idempotency;

/// <summary>
/// Endpoint metadata of <see cref="IdempotencyEndpointConventionBuilderExtensions.RequireIdempotencyKey"/>: the request
/// header <see cref="HeaderName"/> is required. Read by the middleware and, as <see cref="IRequestHeaderMetadata"/>,
/// the OpenAPI document.
/// </summary>
public sealed class IdempotencyKeyMetadata : IRequestHeaderMetadata
{
    internal IdempotencyKeyMetadata(TimeSpan retention) =>
        Description = "A unique key per create attempt (a UUID) as a quoted string (RFC 9651) of 1 to 255 printable "
            + "ASCII characters: \"8e03978e-40d5-43e8-bc93-6894a57f9324\", quotes included. Repeat the request "
            + "with the same key to get the same response without a second effect (Idempotent-Replayed: true). "
            + "The key belongs to the request's fingerprint, a SHA-256 hash of method, path, query and body: "
            + "with another request it is 422, while the first is running 409; missing or malformed 400. It "
            + "expires "
            + string.Create(CultureInfo.InvariantCulture, $"{retention.TotalHours:0.##}")
            + " hours after the first request.";

    /// <summary>The request header: <c>Idempotency-Key</c>.</summary>
    public string HeaderName { get; } = IdempotencyHeaders.Key;

    /// <summary>Always <see langword="true"/>: missing is 400.</summary>
    public bool IsRequired { get; } = true;

    /// <summary>What the client sends, the fingerprint and the configured expiry.</summary>
    public string Description { get; }
}

/// <summary>
/// Endpoint metadata of <see cref="IdempotencyEndpointConventionBuilderExtensions.WithIdempotencyStore{TBuilder}"/>:
/// the keyed <see cref="IIdempotencyStore"/> of the endpoint's module. Wins over the module of <c>MapModules</c>.
/// </summary>
/// <param name="serviceKey">The DI service key.</param>
public sealed class IdempotencyStoreMetadata(
    object serviceKey
)
{
    /// <summary>The DI service key of the store.</summary>
    public object ServiceKey { get; } = serviceKey ?? throw new ArgumentNullException(nameof(serviceKey));
}
