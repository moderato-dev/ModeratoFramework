namespace Moderato.Testing.Architecture;

/// <summary>A property of a contract schema in the generated OpenAPI document.</summary>
/// <param name="Schema">The schema (contract type) name.</param>
/// <param name="Property">The property name.</param>
/// <param name="HasExample">Whether the property has an example.</param>
public sealed record SchemaProperty(string Schema, string Property, bool HasExample);
