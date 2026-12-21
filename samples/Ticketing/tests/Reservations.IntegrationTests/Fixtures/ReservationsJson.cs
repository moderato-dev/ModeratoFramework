using System.Text.Json;

namespace Reservations.IntegrationTests.Fixtures;

public static class ReservationsJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
