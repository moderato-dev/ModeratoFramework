namespace Moderato.AspNetCore.Endpoints;

/// <summary>
/// An endpoint as the architecture convention tests see it; map it onto
/// <c>Moderato.Testing.Architecture.EndpointDescriptor</c>
/// (<c>new EndpointDescriptor(e.Name, e.HttpMethod, e.Route, e.ResponseType, e.IsList)</c>).
/// </summary>
/// <param name="Name">The endpoint name (<c>WithName</c>), else its display name.</param>
/// <param name="HttpMethod">One HTTP method (<c>GET</c>, <c>QUERY</c>); an endpoint with several is described once per
/// method.</param>
/// <param name="Route">The full route pattern, group prefix included (<c>/banking/customers/{customerId}</c>).</param>
/// <param name="ResponseType">The body type of the success response (lowest 2xx with a type); <see langword="null"/>
/// without one.</param>
/// <param name="IsList">The handler takes a <c>PageRequest</c> (query string or body): the endpoint answers a
/// list.</param>
/// <param name="Module">The module that mapped it (<see cref="ModuleEndpointMetadata"/>); <see langword="null"/>
/// outside a module.</param>
public sealed record EndpointInfo(
    string Name,
    string HttpMethod,
    string Route,
    Type? ResponseType,
    bool IsList,
    string? Module
);
