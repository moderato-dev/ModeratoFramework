namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// A response with an <c>ETag</c> header in the OpenAPI document, as the version convention test reads it.
/// </summary>
/// <param name="Operation">The operation, e.g. <c>GET /accounts/{accountId}</c>.</param>
/// <param name="HasVersion">The body schema has a <c>version</c> property of type integer.</param>
public sealed record OpenApiETagResponse(string Operation, bool HasVersion);
