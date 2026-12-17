using System.Text.Json;

namespace Payments.IntegrationTests.Fixtures;

/// <summary>The wire's JSON: web defaults (typed IDs and enums carry their own converter).</summary>
public static class PaymentsJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
