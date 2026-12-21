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
    private IdempotencyKeyMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static IdempotencyKeyMetadata Instance { get; } = new();

    /// <summary>The request header: <c>Idempotency-Key</c>.</summary>
    public string HeaderName { get; } = IdempotencyHeaders.Key;

    /// <summary>Always <see langword="true"/>: missing is 400.</summary>
    public bool IsRequired { get; } = true;

    /// <summary>What the client sends.</summary>
    public string Description { get; } =
        "A unique key per create attempt (a UUID), 1 to 255 visible ASCII characters. Repeat the request with the same "
        + "key to get the same response "
        + "without a second effect; the same key with another request is 422, while the first is running 409. Kept 24 "
            + "hours.";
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
