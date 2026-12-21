namespace Moderato.Auditing.Primitives.Tests;

public sealed class AnAuditScopeId
{
    private sealed class FixedTime(
        DateTimeOffset now
    ) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Is_a_time_ordered_guid_from_the_clock()
    {
        var earlier = AuditScopeId.New(new FixedTime(new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero)));
        var later = AuditScopeId.New(new FixedTime(new DateTimeOffset(2026, 1, 2, 0, 0, 0, TimeSpan.Zero)));

        Assert.Equal(7, earlier.Value.Version);
        Assert.True(earlier.Value.CompareTo(later.Value) < 0);
    }

    [Fact]
    public void Formats_and_parses_round_trip()
    {
        var id = new AuditScopeId(Guid.Parse("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47"));

        Assert.Equal("0193a6f2-7c41-7d2e-9b10-5f3c2a1e8d47", id.ToString());
        Assert.Equal(id, AuditScopeId.Parse(id.ToString(), null));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not-a-guid")]
    [InlineData("00000000-0000-0000-0000-000000000000")]
    public void Does_not_try_parse_an_invalid_value(string? value) =>
        Assert.False(AuditScopeId.TryParse(value, null, out _));

    [Fact]
    public void Rejects_the_empty_guid() => Assert.Throws<ArgumentException>(() => new AuditScopeId(Guid.Empty));
}
