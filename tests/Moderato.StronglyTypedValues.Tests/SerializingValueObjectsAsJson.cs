using System.Text.Json;
using Moderato.StronglyTypedValues.Json;
using Moderato.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.StronglyTypedValues.Tests;

/// <summary>
/// The JSON edge validates: the generated converter calls <c>TryCreate</c>; an invalid value is a
/// <see cref="ValueObjectJsonException"/> carrying the error, with the JSON path System.Text.Json adds.
/// </summary>
public sealed class SerializingValueObjectsAsJson
{
    [Fact]
    public void A_contract_with_value_objects_round_trips_as_raw_values()
    {
        var signup = new Signup(
            EmailAddress.Create("ada@example.com").Value,
            Price.Create(9.95m).Value,
            BirthDate.From(new DateOnly(1990, 5, 17)));

        var json = JsonSerializer.Serialize(signup, JsonSerializerOptions.Web);

        Assert.Equal("""{"email":"ada@example.com","price":9.95,"birthDate":"1990-05-17"}""", json);
        Assert.Equal(signup, JsonSerializer.Deserialize<Signup>(json, JsonSerializerOptions.Web));
    }

    [Fact]
    public void Reading_normalizes_like_Create()
    {
        var signup = JsonSerializer.Deserialize<Signup>(
            """{"email":" ADA@example.com ","price":1,"birthDate":null}""",
            JsonSerializerOptions.Web)!;

        Assert.Equal("ada@example.com", signup.Email.Value);
        Assert.Null(signup.BirthDate);
    }

    [Fact]
    public void An_invalid_value_is_a_ValueObjectJsonException_with_the_error_and_the_path()
    {
        var exception = Assert.Throws<ValueObjectJsonException>(() =>
            JsonSerializer.Deserialize<Signup>(
                """{"email":"ada@example.com","price":-3,"birthDate":null}""",
                JsonSerializerOptions.Web));

        Assert.Equal(new InvalidPriceError(-3m), exception.Error);
        Assert.Equal("$.price", exception.Path);
    }

    [Theory]
    [InlineData("""{"email":5,"price":1,"birthDate":null}""")]
    [InlineData("""{"email":"a@b","price":1,"birthDate":"17/05/1990"}""")]
    public void A_value_of_the_wrong_kind_is_a_plain_JsonException(string json)
    {
        var exception = Assert.ThrowsAny<JsonException>(
            () => JsonSerializer.Deserialize<Signup>(json, JsonSerializerOptions.Web));

        Assert.IsNotType<ValueObjectJsonException>(exception);
    }

    [Fact]
    public void A_missing_value_object_fails_when_constructor_parameters_are_required()
    {
        var options = new JsonSerializerOptions(JsonSerializerOptions.Web)
        {
            RespectRequiredConstructorParameters = true
        };

        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<Signup>("""{"price":1}""", options));
    }

    [Fact]
    public void Writing_a_default_that_the_reader_would_reject_throws()
    {
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Serialize(default(EmailAddress)));
        Assert.ThrowsAny<JsonException>(
            () => JsonSerializer.Serialize(
                new Signup(default, Price.Create(1m).Value, null),
                JsonSerializerOptions.Web));
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Serialize(default(Price)));
    }

    [Fact]
    public void Value_objects_are_dictionary_keys()
    {
        var prices = new Dictionary<EmailAddress, int> { [EmailAddress.Create("a@b").Value] = 1 };

        var json = JsonSerializer.Serialize(prices);

        Assert.Equal("""{"a@b":1}""", json);
        Assert.Equal(prices, JsonSerializer.Deserialize<Dictionary<EmailAddress, int>>(json));
        Assert.ThrowsAny<JsonException>(
            () => JsonSerializer.Deserialize<Dictionary<EmailAddress, int>>("""{"no-at":1}"""));
    }
}
