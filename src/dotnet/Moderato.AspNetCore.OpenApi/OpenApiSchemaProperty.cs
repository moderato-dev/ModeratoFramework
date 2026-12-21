namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// A property of a component schema in the OpenAPI document, as the contract-example convention test reads it.
/// </summary>
/// <param name="Schema">The schema (component) name, e.g. <c>OpenAccountRequest</c>.</param>
/// <param name="Property">The property name as serialized, e.g. <c>name</c>.</param>
/// <param name="HasExample">The property has an example, or refers to another component.</param>
public sealed record OpenApiSchemaProperty(string Schema, string Property, bool HasExample);
