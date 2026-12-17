using System.Text.Json;

namespace Ticketing.FlowTests.Fixtures;

/// <summary>The wire's JSON: web defaults (typed IDs and enums carry their own converter).</summary>
public static class TicketingJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
