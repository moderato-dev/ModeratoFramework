using System.Text.Json;
using Banking.Domain.Shared;
using Moderato.Ids.Json;

namespace Banking.IntegrationTests.Fixtures;

/// <summary>The app's JSON as a client reads it: web defaults and the module's typed ID converters.</summary>
internal static class BankingJson
{
    public static JsonSerializerOptions Options { get; } = Create();

    private static JsonSerializerOptions Create()
    {
        var options = new JsonSerializerOptions(JsonSerializerOptions.Web);
        options.Converters.AddStronglyTypedIds(BankingStronglyTypedIds.Catalog);
        return options;
    }
}
