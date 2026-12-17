using System.Text.Json;

namespace Catalog.IntegrationTests.Fixtures;

/// <summary>The wire's JSON: web defaults (typed IDs and enums carry their own converter).</summary>
public static class CatalogJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
