using System.Text.Json;
using Catalog.Domain.Shared;
using Moderato.Ids.Json;
using Payments.Domain.Shared;
using Reservations.Domain.Shared;

namespace Ticketing.FlowTests.Fixtures;

/// <summary>The wire's JSON: web defaults plus every module's typed IDs as primitives.</summary>
public static class TicketingJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.AddStronglyTypedIds(CatalogStronglyTypedIds.Catalog);
        options.Converters.AddStronglyTypedIds(ReservationsStronglyTypedIds.Catalog);
        options.Converters.AddStronglyTypedIds(PaymentsStronglyTypedIds.Catalog);
        return options;
    }
}
