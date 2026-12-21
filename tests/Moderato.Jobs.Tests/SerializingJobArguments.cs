using System.Text.Json;
using Moderato.Results;
using Moderato.StronglyTypedValues;

namespace Moderato.Jobs.Tests;

/// <summary>
/// Job arguments respect required constructor parameters and nullable annotations (ADR-0042): an absent value object
/// fails the job instead of arriving as an unvalidated <c>default</c>, and a <c>null</c> in a non-nullable member fails
/// on enqueue.
/// </summary>
public sealed class SerializingJobArguments
{
    private readonly JobSerializer _serializer = new([]);

    [Fact]
    public void Arguments_without_a_value_object_are_rejected_on_read() =>
        Assert.ThrowsAny<JsonException>(() => _serializer.Deserialize<RemindArgs>("""{"note":"x"}"""));

    [Fact]
    public void A_null_in_a_non_nullable_member_is_rejected_on_enqueue() =>
        Assert.ThrowsAny<JsonException>(
            () => _serializer.Serialize(new RemindArgs(ReminderCode.Create("ABC").Value, null!)));

    [Fact]
    public void Complete_arguments_round_trip()
    {
        var args = new RemindArgs(ReminderCode.Create("ABC").Value, "x");

        Assert.Equal(args, _serializer.Deserialize<RemindArgs>(_serializer.Serialize(args)));
    }
}

/// <summary>Job arguments with a value object.</summary>
/// <param name="Code">Required.</param>
/// <param name="Note">Required, non-nullable.</param>
public sealed record RemindArgs(ReminderCode Code, string Note);

/// <summary>Three characters.</summary>
[ValueObject<string>]
public readonly partial record struct ReminderCode
{
    private static InvalidReminderCodeError? Validate(string value) =>
        value.Length == 3 ? null : new InvalidReminderCodeError();
}

/// <summary>The reminder code is not valid.</summary>
public sealed record InvalidReminderCodeError() : InvalidError("tests.reminder-code-invalid");
