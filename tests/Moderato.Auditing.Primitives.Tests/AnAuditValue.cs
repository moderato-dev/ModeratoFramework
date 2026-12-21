namespace Moderato.Auditing.Primitives.Tests;

public sealed class AnAuditValue
{
    [Fact]
    public void Keeps_text_as_text()
    {
        AuditValue value = "Holiday savings";

        Assert.Equal((AuditValueKind.Text, "Holiday savings"), (value.Kind, value.Value));
    }

    [Fact]
    public void Keeps_whole_numbers_as_64_bit_integers()
    {
        AuditValue value = 42;

        Assert.Equal((AuditValueKind.WholeNumber, (object)42L), (value.Kind, value.Value));
    }

    [Fact]
    public void Keeps_amounts_as_decimals()
    {
        AuditValue value = 12.50m;

        Assert.Equal((AuditValueKind.Number, (object)12.50m), (value.Kind, value.Value));
    }

    [Fact]
    public void Keeps_flags_as_booleans()
    {
        AuditValue value = true;

        Assert.Equal((AuditValueKind.Flag, (object)true), (value.Kind, value.Value));
    }

    [Fact]
    public void Keeps_ids_as_guids()
    {
        var id = Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47");
        AuditValue value = id;

        Assert.Equal((AuditValueKind.Identifier, (object)id), (value.Kind, value.Value));
    }

    [Fact]
    public void Keeps_moments_as_timestamps()
    {
        var moment = new DateTimeOffset(2026, 12, 10, 9, 30, 0, TimeSpan.FromHours(1));
        AuditValue value = moment;

        Assert.Equal((AuditValueKind.Timestamp, (object)moment), (value.Kind, value.Value));
    }

    [Fact]
    public void Keeps_calendar_dates_as_dates()
    {
        var date = new DateOnly(2026, 12, 10);
        AuditValue value = date;

        Assert.Equal((AuditValueKind.Date, (object)date), (value.Kind, value.Value));
    }

    [Fact]
    public void Is_equal_to_a_value_of_the_same_kind_and_value() =>
        Assert.Equal(AuditValue.FromInt64(7), (AuditValue)7);

    [Fact]
    public void Differs_from_the_same_number_of_another_kind() =>
        Assert.NotEqual(AuditValue.FromInt64(7), AuditValue.FromDecimal(7m));

    [Fact]
    public void Rejects_null_text() => Assert.Throws<ArgumentNullException>(() => AuditValue.FromString(null!));
}
