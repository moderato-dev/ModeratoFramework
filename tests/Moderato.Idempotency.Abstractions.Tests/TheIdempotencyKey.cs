namespace Moderato.Idempotency.Abstractions.Tests;

public sealed class TheIdempotencyKey
{
    [Fact]
    public void Has_a_fixed_length_storage_id_of_all_its_parts()
    {
        var key = new IdempotencyKey("acme", "user-1", "POST /accounts", "8e03978e-40d5-43e8-bc93-6894a57f9324");

        Assert.Matches("^[0-9a-f]{64}$", key.Id);
        Assert.Equal(
            key.Id,
            new IdempotencyKey("acme", "user-1", "POST /accounts", "8e03978e-40d5-43e8-bc93-6894a57f9324").Id);
    }

    [Fact]
    public void Keeps_the_parts_apart_in_its_storage_id()
    {
        Assert.NotEqual(
            new IdempotencyKey("ab", "c", "POST /x", "k").Id,
            new IdempotencyKey("a", "bc", "POST /x", "k").Id);
        Assert.NotEqual(
            new IdempotencyKey(null, "u", "POST /x", "k").Id,
            new IdempotencyKey(string.Empty, "u", "POST /x", "k").Id);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void Needs_an_endpoint_and_a_key(string blank)
    {
        Assert.ThrowsAny<ArgumentException>(() => new IdempotencyKey("acme", "u", blank, "k"));
        Assert.ThrowsAny<ArgumentException>(() => new IdempotencyKey("acme", "u", "POST /x", blank));
    }
}
