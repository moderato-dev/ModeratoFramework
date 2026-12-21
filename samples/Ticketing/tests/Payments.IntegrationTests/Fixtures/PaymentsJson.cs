using System.Text.Json;

namespace Payments.IntegrationTests.Fixtures;

public static class PaymentsJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web);
}
