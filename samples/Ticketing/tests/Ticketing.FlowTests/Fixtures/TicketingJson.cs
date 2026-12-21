using System.Text.Json;

namespace Ticketing.FlowTests.Fixtures;

public static class TicketingJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
