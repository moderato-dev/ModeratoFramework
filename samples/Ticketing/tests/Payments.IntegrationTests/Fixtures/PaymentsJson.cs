using System.Text.Json;
using Moderato.Ids.Json;
using Payments.Domain.Shared;
using Reservations.Domain.Shared;

namespace Payments.IntegrationTests.Fixtures;

/// <summary>The wire's JSON: web defaults plus Payments' and Reservations' typed IDs as primitives (enums carry their own converter).</summary>
public static class PaymentsJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerDefaults.Web);
        options.Converters.AddIds(PaymentsIds.Catalog);
        options.Converters.AddIds(ReservationsIds.Catalog);
        return options;
    }
}
