using Moderato.AspNetCore.Endpoints;

namespace Moderato.AspNetCore.ETags;

/// <summary>
/// Endpoint metadata of <see cref="ETagEndpointConventionBuilderExtensions.ProducesETag"/>: the success response
/// carries <see cref="ResponseHeaderName"/>; <see cref="ConditionalHeaderName"/> may turn it into 304. The OpenAPI
/// document reads it as <see cref="IResponseHeaderMetadata"/> (<c>ETag</c>) and <see cref="IRequestHeaderMetadata"/>
/// (optional <c>If-None-Match</c>).
/// </summary>
public sealed class ETagMetadata : IResponseHeaderMetadata, IRequestHeaderMetadata
{
    private ETagMetadata()
    {
    }

    /// <summary>The one instance.</summary>
    public static ETagMetadata Instance { get; } = new();

    /// <summary>The response header: <c>ETag</c>.</summary>
    public string ResponseHeaderName { get; } = "ETag";

    /// <summary>The optional request header: <c>If-None-Match</c>.</summary>
    public string ConditionalHeaderName { get; } = "If-None-Match";

    /// <summary>What the client does with it.</summary>
    public string Description { get; } =
        "The version of the resource as a strong ETag. Send it back as If-None-Match to get 304 while unchanged, or as "
        + "If-Match to update.";

    /// <summary>What the client sends as <see cref="ConditionalHeaderName"/>.</summary>
    public string ConditionalDescription { get; } =
        "The ETag of the version the client has. Unchanged: 304 without a body.";

    string IResponseHeaderMetadata.HeaderName => ResponseHeaderName;

    IReadOnlyList<int> IResponseHeaderMetadata.StatusCodes => [];

    string IRequestHeaderMetadata.HeaderName => ConditionalHeaderName;

    bool IRequestHeaderMetadata.IsRequired => false;

    string IRequestHeaderMetadata.Description => ConditionalDescription;
}
