using System.Data.SqlTypes;

namespace Moderato.StronglyTypedValues.Tests;

/// <summary>
/// SQL Server sorts <c>uniqueidentifier</c> on its last 6 bytes first (<see cref="SqlGuid"/> compares like the server),
/// so an RFC version 7 Guid is not in insert order there: a clustered primary key on it splits pages. A
/// <see cref="GuidKind.SqlServerSequential"/> Guid puts the timestamp where SQL Server looks first.
/// </summary>
public sealed class OrderingGuidsOnSqlServer
{
    private static readonly DateTimeOffset Start = new(2026, 12, 16, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Version_7_guids_are_not_in_creation_order_on_SQL_Server()
    {
        var created = CreateOneMillisecondApart(Guid.CreateVersion7);

        Assert.NotEqual(created, SortLikeSqlServer(created));
    }

    [Fact]
    public void SqlServerSequential_guids_are_in_creation_order_on_SQL_Server()
    {
        var created = CreateOneMillisecondApart(SqlServerSequentialGuid.Create);

        Assert.Equal(created, SortLikeSqlServer(created));
    }

    [Fact]
    public void SqlServerSequential_guids_of_the_same_millisecond_differ() =>
        Assert.NotEqual(SqlServerSequentialGuid.Create(Start), SqlServerSequentialGuid.Create(Start));

    [Fact]
    public void SqlServerSequential_guid_keeps_the_timestamp_in_its_last_6_bytes()
    {
        var bytes = SqlServerSequentialGuid.Create(Start).ToByteArray();
        var milliseconds = Start.ToUnixTimeMilliseconds();

        Assert.Equal(
            [
                (byte)(milliseconds >> 40),
                (byte)(milliseconds >> 32),
                (byte)(milliseconds >> 24),
                (byte)(milliseconds >> 16),
                (byte)(milliseconds >> 8),
                (byte)milliseconds
            ],
            bytes[10..]);
    }

    private static List<Guid> CreateOneMillisecondApart(Func<DateTimeOffset, Guid> create) =>
        [.. Enumerable.Range(0, 100).Select(offset => create(Start.AddMilliseconds(offset)))];

    private static List<Guid> SortLikeSqlServer(List<Guid> guids) =>
        [.. guids.OrderBy(guid => new SqlGuid(guid))];
}
