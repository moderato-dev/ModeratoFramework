namespace Moderato.Testing.Architecture;

/// <summary>
/// An endpoint as the convention tests see it; the endpoint package (or any test host) maps its metadata onto this.
/// </summary>
/// <param name="Name">The endpoint name (<c>ListAccounts</c>).</param>
/// <param name="HttpMethod">The HTTP method (<c>GET</c>, <c>QUERY</c>).</param>
/// <param name="Route">The route pattern.</param>
/// <param name="ResponseType">The body type of the success response; <see langword="null"/> without a body.</param>
/// <param name="IsList">Whether the endpoint is declared as a list, whatever its body type.</param>
public sealed record EndpointDescriptor(
    string Name,
    string HttpMethod,
    string Route,
    Type? ResponseType,
    bool IsList = false
);
