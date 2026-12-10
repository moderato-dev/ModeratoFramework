namespace Moderato.AspNetCore.ETags;

/// <summary>
/// Endpoint metadata of <see cref="ETagEndpointConventionBuilderExtensions.RequireIfMatch"/>: the request header
/// <see cref="HeaderName"/> is required. For the OpenAPI document and for <see cref="IfMatchVersion"/>.
/// </summary>
public sealed class IfMatchMetadata
{
    /// <summary>The one instance.</summary>
    public static IfMatchMetadata Instance { get; } = new();

    private IfMatchMetadata()
    {
    }

    /// <summary>The request header: <c>If-Match</c>.</summary>
    public string HeaderName { get; } = "If-Match";

    /// <summary>Always <see langword="true"/>: missing is 428.</summary>
    public bool IsRequired { get; } = true;

    /// <summary>What the client sends.</summary>
    public string Description { get; } =
        "The ETag of the version the change is based on, as read with GET. Missing: 428. Not one version ETag: 400. Another version: 412.";
}
