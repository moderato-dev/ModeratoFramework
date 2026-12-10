namespace Moderato.AspNetCore.ETags;

/// <summary>
/// Endpoint metadata of <see cref="ETagEndpointConventionBuilderExtensions.ProducesETag"/>: the success response carries
/// <see cref="ResponseHeaderName"/>; <see cref="ConditionalHeaderName"/> may turn it into 304. For the OpenAPI document.
/// </summary>
public sealed class ETagMetadata
{
    /// <summary>The one instance.</summary>
    public static ETagMetadata Instance { get; } = new();

    private ETagMetadata()
    {
    }

    /// <summary>The response header: <c>ETag</c>.</summary>
    public string ResponseHeaderName { get; } = "ETag";

    /// <summary>The optional request header: <c>If-None-Match</c>.</summary>
    public string ConditionalHeaderName { get; } = "If-None-Match";

    /// <summary>What the client does with it.</summary>
    public string Description { get; } =
        "The version of the resource as a strong ETag. Send it back as If-None-Match to get 304 while unchanged, or as If-Match to update.";
}
