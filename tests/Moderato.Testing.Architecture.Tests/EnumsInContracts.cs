using System.Reflection;
using Moderato.Testing.Architecture.Tests.Fixtures;
using Xunit;

namespace Moderato.Testing.Architecture.Tests;

public sealed class EnumsInContracts : IDisposable
{
    private readonly Sample _sample = new();

    public void Dispose() => _sample.Dispose();

    [Fact]
    public void Enums_with_a_string_converter_and_enums_no_contract_carries_conform()
    {
        var contracts = AddContracts("""
            public sealed record AccountResponse(
                Status Status, Status? Previous, IReadOnlyList<Status> History, IReadOnlyDictionary<Plain, string> Names,
                [property: JsonConverter(typeof(JsonStringEnumConverter<DayOfWeek>))] DayOfWeek Day,
                [property: JsonIgnore] Plain Hidden, Amount Amount, AccountResponse? Parent);

            [JsonConverter(typeof(AmountConverter))]
            public sealed record Amount(Plain Kind);

            public sealed class AmountConverter : JsonConverter<Amount>
            {
                public override Amount? Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) => null;
                public override void Write(Utf8JsonWriter writer, Amount value, JsonSerializerOptions options) { }
            }
            """);

        ModuleConventions.For(module => module.ApplicationContracts(contracts)).EnumsAreStringsOnTheWire();
    }

    [Theory]
    [InlineData("public sealed record AccountResponse(Plain Status);")]
    [InlineData("public sealed record AccountResponse(Plain? Status);")]
    [InlineData("public sealed record AccountResponse(IReadOnlyList<Plain> Statuses);")]
    [InlineData("public sealed record AccountResponse(Plain[] Statuses);")]
    [InlineData("public sealed record AccountResponse(IReadOnlyDictionary<string, Plain> Statuses);")]
    [InlineData("public sealed record AccountResponse(Moderato.Contracts.PagedResult<Item> Items);")]
    [InlineData("""
        public sealed record AccountResponse(
            [property: JsonConverter(typeof(JsonNumberEnumConverter<Plain>))] Plain Status);
        """)]
    public void An_enum_that_goes_out_as_a_number_is_listed(string response)
    {
        var contracts = AddContracts(response);

        var message = Violations.Of(() =>
            ModuleConventions.For(module => module.ApplicationContracts(contracts)).EnumsAreStringsOnTheWire());

        Assert.Contains("JsonStringEnumConverter<Plain>", message, StringComparison.Ordinal);
    }

    private Assembly AddContracts(string source)
    {
        _sample.Add("Banking.Domain.Shared", """
            using System.Text.Json.Serialization;

            namespace Banking.Domain.Shared;

            [JsonConverter(typeof(JsonStringEnumConverter<Status>))]
            public enum Status { Open }
            public enum Plain { Open }
            public sealed record Item(Plain Kind);
            """);
        return _sample.Add("Banking.Application.Contracts", $"""
            using System;
            using System.Collections.Generic;
            using System.Text.Json;
            using System.Text.Json.Serialization;
            using Banking.Domain.Shared;

            namespace Banking.Contracts;

            {source}
            """);
    }
}
