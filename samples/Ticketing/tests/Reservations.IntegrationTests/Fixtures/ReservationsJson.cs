using System.Text.Json;
using Catalog.Domain.Shared;
using Reservations.Domain.Shared;
using Moderato.Ids.Json;

namespace Reservations.IntegrationTests.Fixtures;

/// <summary>The wire's JSON: web defaults plus Reservations' and Catalog's typed IDs as primitives (enums carry their own string converter).</summary>
public static class ReservationsJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.AddStronglyTypedIds(ReservationsStronglyTypedIds.Catalog);
        options.Converters.AddStronglyTypedIds(CatalogStronglyTypedIds.Catalog);
        return options;
    }
}
