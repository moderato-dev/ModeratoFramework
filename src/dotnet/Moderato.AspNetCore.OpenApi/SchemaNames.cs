using System.Collections.Concurrent;

namespace Moderato.AspNetCore.OpenApi;

/// <summary>
/// Schema names are the simple type name, so two contract types of the same name (two modules' <c>TicketType</c>) would
/// become one schema and one would describe the other. The second type to claim a name fails the document, naming both
/// types.
/// </summary>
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
                + "generated client "
                + "would describe one with the other. Rename one of them (e.g. with its module as prefix), or pass "
                    + "AddModeratoOpenApi a "
                + "configure that sets CreateSchemaReferenceId to tell them apart.");
        }

        return name;
    }
}
