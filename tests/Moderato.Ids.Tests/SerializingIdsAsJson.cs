using System.Text.Json;
using Moderato.Ids.Json;
using Moderato.Ids.Tests.Fixtures;

namespace Moderato.Ids.Tests;

/// <summary>An ID serializes as its raw value: numbers stay numbers, Guids and strings are strings.</summary>
public sealed class SerializingIdsAsJson
{
    private static readonly JsonSerializerOptions Options = CreateOptions();

    private static readonly AccountId Account = new(new Guid("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47"));

    [Fact]
    public void Long_and_int_ids_are_json_numbers()
    {
        Assert.Equal("42", JsonSerializer.Serialize(new CustomerId(42), Options));
        Assert.Equal("7", JsonSerializer.Serialize(new BranchId(7), Options));
    }

    [Fact]
    public void Guid_and_string_ids_are_json_strings()
    {
        Assert.Equal("\"0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47\"", JsonSerializer.Serialize(Account, Options));
        Assert.Equal("\"acme\"", JsonSerializer.Serialize(new TenantId("acme"), Options));
    }

    [Fact]
    public void A_payload_with_ids_round_trips()
    {
        var transfer = new Transfer(Account, new CustomerId(42), new BranchId(7), new TenantId("acme"), Approver: null);

        var json = JsonSerializer.Serialize(transfer, Options);

        Assert.Equal(
            """{"From":"0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47","Customer":42,"Branch":7,"Tenant":"acme","Approver":null}""",
            json);
        Assert.Equal(transfer, JsonSerializer.Deserialize<Transfer>(json, Options));
    }

    [Fact]
    public void A_nullable_id_reads_a_value_or_null()
    {
        Assert.Equal(new CustomerId(42), JsonSerializer.Deserialize<CustomerId?>("42", Options));
        Assert.Null(JsonSerializer.Deserialize<CustomerId?>("null", Options));
    }

    [Fact]
    public void Ids_are_dictionary_keys()
    {
        var balances = new Dictionary<CustomerId, decimal> { [new CustomerId(42)] = 10m };

        var json = JsonSerializer.Serialize(balances, Options);

        Assert.Equal("""{"42":10}""", json);
        Assert.Equal(balances, JsonSerializer.Deserialize<Dictionary<CustomerId, decimal>>(json, Options));
    }

    [Theory]
    [InlineData("\"42\"")]
    [InlineData("4.2")]
    [InlineData("null")]
    public void A_value_of_the_wrong_kind_is_a_JsonException(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<CustomerId>(json, Options));

    [Theory]
    [InlineData("42")]
    [InlineData("null")]
    public void A_string_id_needs_a_json_string(string json) =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<TenantId>(json, Options));

    [Fact]
    public void An_invalid_dictionary_key_is_a_JsonException() =>
        Assert.Throws<JsonException>(() => JsonSerializer.Deserialize<Dictionary<CustomerId, int>>("""{"abc":1}""", Options));

    [Fact]
    public void Adds_one_converter_per_id_in_the_catalog()
    {
        var options = new JsonSerializerOptions();

        options.Converters.AddStronglyTypedIds(TestsStronglyTypedIds.Catalog);

        Assert.Equal(4, options.Converters.Count);
        Assert.IsType<IdJsonConverter<CustomerId, long>>(options.Converters.Single(converter => converter.Type == typeof(CustomerId)));
    }

    private static JsonSerializerOptions CreateOptions()
    {
        var options = new JsonSerializerOptions();
        options.Converters.AddStronglyTypedIds(TestsStronglyTypedIds.Catalog);
        return options;
    }
}
