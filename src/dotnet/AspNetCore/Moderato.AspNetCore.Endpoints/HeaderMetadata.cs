namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// Endpoint metadata: the endpoint reads a request header (<c>If-Match</c>, <c>Idempotency-Key</c>, ...). Packages
/// attach it; the OpenAPI document lists it as a header parameter, so neither side references the other.
/// </summary>
public interface IRequestHeaderMetadata
{
    /// <summary>The header name, e.g. <c>If-Match</c>.</summary>
    string HeaderName { get; }

    /// <summary>Whether a request without it is refused.</summary>
    bool IsRequired { get; }

    /// <summary>What the client sends, for the API documentation.</summary>
    string Description { get; }
}

/// <summary>
/// Endpoint metadata: responses of the endpoint carry a header (<c>ETag</c>, <c>Retry-After</c>, ...). The OpenAPI
/// document adds it to the matching responses.
/// </summary>
public interface IResponseHeaderMetadata
{
    /// <summary>The header name, e.g. <c>ETag</c>.</summary>
    string HeaderName { get; }

    /// <summary>What the header means to the client, for the API documentation.</summary>
    string Description { get; }

    /// <summary>The statuses of the responses that carry it; empty: every success (2xx) response and 304.</summary>
    IReadOnlyList<int> StatusCodes { get; }
}

/// <summary>
/// A response header of an endpoint, as plain metadata: <c>.WithMetadata(new ResponseHeaderMetadata("Retry-After",
/// "...", 409, 429))</c>.
/// </summary>
/// <param name="HeaderName">The header name.</param>
/// <param name="Description">What the header means to the client.</param>
/// <param name="StatusCodes">The statuses of the responses that carry it; none: every success (2xx) response and
/// 304.</param>
public sealed record ResponseHeaderMetadata(
    string HeaderName,
    string Description,
    params IReadOnlyList<int> StatusCodes) : IResponseHeaderMetadata;
