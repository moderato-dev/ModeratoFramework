namespace Moderato.Auditing.Abstractions.Tests;

public sealed class AnAuditFieldChange
{
    [Fact]
    public void Records_the_old_and_new_value()
    {
        var change = new AuditFieldChange("name", "Savings", "Holiday savings");

        Assert.Equal((AuditValue?)"Savings", change.OldValue);
        Assert.Equal((AuditValue?)"Holiday savings", change.NewValue);
        Assert.False(change.IsValueExcluded);
    }

    [Fact]
    public void Records_only_the_field_when_its_value_is_excluded()
    {
        var change = AuditFieldChange.ValueExcluded("iban");

        Assert.Equal("iban", change.Field);
        Assert.Null(change.OldValue);
        Assert.Null(change.NewValue);
        Assert.True(change.IsValueExcluded);
    }

    [Fact]
    public void Differs_from_a_change_to_null() =>
        Assert.NotEqual(new AuditFieldChange("iban", null, null), AuditFieldChange.ValueExcluded("iban"));
}
