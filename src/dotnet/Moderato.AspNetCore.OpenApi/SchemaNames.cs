using System.Collections.Concurrent;

namespace Moderato.AspNetCore.OpenApi;

// A schema is named after its simple type name: a second type of that name would silently get the first one's schema.
internal sealed class SchemaNames
{
    private readonly ConcurrentDictionary<string, Type> _claimed = new(StringComparer.Ordinal);

    public string? Claim(string? name, Type type)
    {
        if (name is null)
            return null;

        var owner = _claimed.GetOrAdd(name, type);
        if (owner != type)
        {
            throw new InvalidOperationException(
                $"Two contract types share the OpenAPI schema name '{name}': {owner.FullName} and {type.FullName}. A "
                + "generated client would describe one with the other. Rename one of them, add a document per module "
                + "(AddModeratoOpenApiDocuments: two modules may then share a name), or set CreateSchemaReferenceId in "
                + "the configure of AddModeratoOpenApi.");
        }

        return name;
    }
}
