using System.Text.Json;
using Moderato.Results;
using Moderato.StronglyTypedValues;

namespace Moderato.Messaging.Tests;

/// <summary>
/// Message bodies respect required constructor parameters and nullable annotations (ADR-0042): an absent value object
/// is poison instead of an unvalidated <c>default</c>, and a <c>null</c> in a non-nullable member fails on write (in
/// <c>Publish</c>).
/// </summary>
public sealed class SerializingMessageBodies
{
    private readonly JsonSerializerOptions _options = new MessageSerializer().Options;

    [Fact]
    public void A_body_without_a_value_object_is_rejected_on_read() =>
        Assert.ThrowsAny<JsonException>(() => JsonSerializer.Deserialize<VoucherIssued>("""{"note":"x"}""", _options));

    [Fact]
    public void A_null_in_a_non_nullable_member_is_rejected_on_write() =>
        Assert.ThrowsAny<JsonException>(
            () => JsonSerializer.Serialize(new VoucherIssued(VoucherCode.Create("ABC").Value, null!), _options));

    [Fact]
    public void A_complete_body_round_trips()
    {
        var message = new VoucherIssued(VoucherCode.Create("ABC").Value, "x");

        Assert.Equal(
            message,
            JsonSerializer.Deserialize<VoucherIssued>(JsonSerializer.Serialize(message, _options), _options));
    }
}

/// <summary>A message body with a value object.</summary>
/// <param name="Code">Required.</param>
/// <param name="Note">Required, non-nullable.</param>
public sealed record VoucherIssued(VoucherCode Code, string Note);

/// <summary>Three upper-case letters.</summary>
[ValueObject<string>]
public readonly partial record struct VoucherCode
{
    private static InvalidVoucherCodeError? Validate(string value) =>
        value.Length == 3 ? null : new InvalidVoucherCodeError();
}

/// <summary>The voucher code is not valid.</summary>
public sealed record InvalidVoucherCodeError() : InvalidError("tests.voucher-code-invalid");
