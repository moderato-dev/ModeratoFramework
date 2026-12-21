using System.Data.SqlTypes;
using System.Globalization;
using Microsoft.Extensions.Time.Testing;
using Moderato.StronglyTypedValues.Tests.Fixtures;

namespace Moderato.StronglyTypedValues.Tests;

public sealed class AnId
{
    [Fact]
    public void Is_created_from_its_value_with_From() => Assert.Equal(new CustomerId(42), CustomerId.From(42));

    [Fact]
    public void Is_equal_to_an_id_with_the_same_value() => Assert.Equal(TenantId.From("acme"), TenantId.From("acme"));

    [Fact]
    public void Formats_as_the_raw_value()
    {
        var account = new Guid("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47");

        Assert.Equal("42", new CustomerId(42).ToString());
        Assert.Equal("7", new BranchId(7).ToString());
        Assert.Equal("acme", TenantId.From("acme").ToString());
        Assert.Equal("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47", new AccountId(account).ToString());
    }

    [Fact]
    public void Formats_and_parses_in_the_invariant_culture_whatever_the_current_culture()
    {
        var original = CultureInfo.CurrentCulture;
        var odd = (CultureInfo)CultureInfo.GetCultureInfo("nl-BE").Clone();
        odd.NumberFormat.NegativeSign = "~";
        CultureInfo.CurrentCulture = odd;
        try
        {
            Assert.Equal("-5", new CustomerId(-5).ToString());
            Assert.Equal(new CustomerId(-5), CustomerId.Parse("-5", odd));
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Default_string_id_formats_as_empty() => Assert.Equal(string.Empty, default(TenantId).ToString());

    [Fact]
    public void Parses_what_it_formats()
    {
        var account = AccountId.New(new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero)));

        Assert.Equal(new CustomerId(long.MaxValue), CustomerId.Parse(new CustomerId(long.MaxValue).ToString(), null));
        Assert.Equal(new BranchId(-1), BranchId.Parse(new BranchId(-1).ToString(), null));
        Assert.Equal(account, AccountId.Parse(account.ToString(), null));
        Assert.Equal(TenantId.From("acme"), TenantId.Parse("acme", null));
    }

    [Fact]
    public void Parses_from_a_span_without_a_string()
    {
        Assert.Equal(new CustomerId(42), CustomerId.Parse("/42".AsSpan(1), null));
        Assert.True(TenantId.TryParse("t:acme".AsSpan(2), null, out var tenant));
        Assert.Equal(TenantId.From("acme"), tenant);
    }

    [Theory]
    [InlineData("abc")]
    [InlineData("")]
    [InlineData("1.5")]
    [InlineData("1 000")]
    [InlineData(null)]
    public void Rejects_text_that_is_not_a_number(string? text)
    {
        Assert.False(CustomerId.TryParse(text, null, out var id));
        Assert.Equal(default, id);
    }

    [Fact]
    public void Rejects_text_that_is_not_a_guid() => Assert.False(AccountId.TryParse("not-a-guid", null, out _));

    [Fact]
    public void Rejects_no_text_for_a_string_id()
    {
        Assert.False(TenantId.TryParse(null, null, out _));
        Assert.Throws<ArgumentNullException>(() => TenantId.Parse(null!, null));
    }

    [Fact]
    public void Throws_FormatException_from_Parse_for_invalid_text() =>
        Assert.Throws<FormatException>(() => CustomerId.Parse("abc", null));

    [Fact]
    public void Keeps_the_members_its_author_wrote() => Assert.Equal(Guid.Empty, AccountId.None.Value);

    [Fact]
    public void V4_id_gets_a_random_version_4_guid_from_New() => Assert.Equal(4, SessionId.New().Value.Version);

    [Fact]
    public void V7_id_gets_a_version_7_guid_of_the_clock_time_from_New()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

        var id = AccountId.New(time);

        Assert.Equal(7, id.Value.Version);
        Assert.Equal(time.GetUtcNow().ToUnixTimeMilliseconds(), ReadVersion7Milliseconds(id.Value));
    }

    [Fact]
    public void SqlServerSequential_id_gets_a_guid_in_SQL_Server_order_from_New()
    {
        var time = new FakeTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));

        var first = LedgerEntryId.New(time);
        time.Advance(TimeSpan.FromMilliseconds(1));
        var second = LedgerEntryId.New(time);

        Assert.True(new SqlGuid(first.Value).CompareTo(new SqlGuid(second.Value)) < 0);
    }

    [Fact]
    public void Time_based_New_rejects_a_missing_clock()
    {
        Assert.Throws<ArgumentNullException>(() => AccountId.New(null!));
        Assert.Throws<ArgumentNullException>(() => LedgerEntryId.New(null!));
    }

    private static long ReadVersion7Milliseconds(Guid guid)
    {
        var bytes = guid.ToByteArray(bigEndian: true);
        return ((long)bytes[
            0] << 40) | ((long)bytes[
                1] << 32) | ((long)bytes[2] << 24) | ((long)bytes[3] << 16) | ((long)bytes[4] << 8) | bytes[5];
    }
}
