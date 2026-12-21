using Microsoft.OpenApi;
using Moderato.StronglyTypedValues;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// The primitive schema of every strongly typed value, from the catalogs: <c>long</c> int64, <c>int</c> int32,
/// <c>decimal</c>
/// number, <c>Guid</c> uuid, <c>DateOnly</c> date, <c>string</c>.
/// </summary>
internal sealed class IdSchemas : IStronglyTypedValueVisitor
{
    private readonly Dictionary<Type, IdSchema> _schemas = [];

    public static IReadOnlyDictionary<Type, IdSchema> From(IEnumerable<IStronglyTypedValueCatalog> catalogs)
    {
        var visitor = new IdSchemas();
        foreach (var catalog in catalogs)
            catalog.Accept(visitor);
        return visitor._schemas;
    }

    public void VisitId<TId, TValue>(string? owner)
        where TId : struct, IId<TId, TValue>
        where TValue : notnull =>
        _schemas[typeof(TId)] = SchemaOf(typeof(TValue));

    public void VisitValueObject<TValueObject, TValue>()
        where TValueObject : struct, IValueObject<TValueObject, TValue>
        where TValue : notnull =>
        _schemas[typeof(TValueObject)] = SchemaOf(typeof(TValue));

    private static IdSchema SchemaOf(Type valueType) =>
        valueType switch
        {
            var value when value == typeof(long) => new IdSchema(JsonSchemaType.Integer, "int64"),
            var value when value == typeof(int) => new IdSchema(JsonSchemaType.Integer, "int32"),
            var value when value == typeof(Guid) => new IdSchema(JsonSchemaType.String, "uuid"),
            var value when value == typeof(decimal) => new IdSchema(JsonSchemaType.Number, "double"),
            var value when value == typeof(DateOnly) => new IdSchema(JsonSchemaType.String, "date"),
            _ => new IdSchema(JsonSchemaType.String, null),
        };
}

/// <summary>A primitive JSON schema type and format.</summary>
/// <param name="Type">The JSON type.</param>
/// <param name="Format">The format, if any.</param>
internal sealed record IdSchema(JsonSchemaType Type, string? Format);
