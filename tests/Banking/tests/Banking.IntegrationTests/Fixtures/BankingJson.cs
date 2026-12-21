using System.Text.Json;

namespace Banking.IntegrationTests.Fixtures;

internal static class BankingJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerOptions.Web);
}
