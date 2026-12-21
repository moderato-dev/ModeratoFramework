namespace Moderato.Testing.Architecture;

/// <summary>
/// A response that carries an <c>ETag</c> header, as the version convention test reads it from the OpenAPI document.
/// </summary>
/// <param name="Operation">The operation, e.g. <c>GET /accounts/{accountId}</c>.</param>
/// <param name="HasVersion">The response body has a <c>version</c> property of type integer (the value clients send
/// back as <c>If-Match</c>, ADR-0048).</param>
public sealed record ETagResponse(string Operation, bool HasVersion);
