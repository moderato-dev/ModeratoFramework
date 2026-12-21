using System.Text.Json;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>
/// The app's JSON as a client reads it: web defaults; strongly typed values carry their own converter.
/// </summary>
internal static class BankingJson
{
    public static JsonSerializerOptions Options { get; } = new(JsonSerializerOptions.Web);
}
