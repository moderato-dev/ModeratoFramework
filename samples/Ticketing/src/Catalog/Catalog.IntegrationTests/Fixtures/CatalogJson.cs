using System.Text.Json;

namespace Catalog.IntegrationTests.Fixtures;

public static class CatalogJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
