using System.Text.Json;
using Catalog.Domain.Shared;
using Moderato.Ids.Json;

namespace Catalog.IntegrationTests.Fixtures;

/// <summary>The wire's JSON: web defaults plus Catalog's typed IDs as primitives (enums carry their own string converter).</summary>
public static class CatalogJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.AddStronglyTypedIds(CatalogStronglyTypedIds.Catalog);
        return options;
    }
}
