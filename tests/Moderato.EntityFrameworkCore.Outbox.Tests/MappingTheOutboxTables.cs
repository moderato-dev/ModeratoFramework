using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Outbox.Tests;

/// <summary>
/// The EF Core model of the outbox and inbox, as documented for the module's migration (no database needed).
/// </summary>
public sealed class MappingTheOutboxTables : IDisposable
{
    private readonly OrdersDbContext _db = new(new DbContextOptionsBuilder<OrdersDbContext>()
        .UseSqlServer("Server=unused;Database=unused;TrustServerCertificate=True").Options);

    public void Dispose() => _db.Dispose();

    [Theory]
    [InlineData("Sequence", "bigint", false)]
    [InlineData("MessageId", "uniqueidentifier", false)]
    [InlineData("Type", "nvarchar(200)", false)]
    [InlineData("Source", "nvarchar(100)", false)]
    [InlineData("OccurredAt", "datetimeoffset", false)]
    [InlineData("Body", "varbinary(max)", false)]
    [InlineData("Headers", "nvarchar(max)", false)]
    [InlineData("PartitionKey", "nvarchar(200)", true)]
    [InlineData("FailedAttempts", "int", false)]
    [InlineData("LastError", "nvarchar(2000)", true)]
    [InlineData("RetryAt", "datetimeoffset", true)]
    [InlineData("LeasedUntil", "datetimeoffset", true)]
    public void Maps_the_outbox_columns(string column, string type, bool isNullable) =>
        AssertColumn(Table("OutboxMessages"), column, type, isNullable);

    [Theory]
    [InlineData("Subscription", "nvarchar(300)", false)]
    [InlineData("MessageId", "uniqueidentifier", false)]
    [InlineData("ProcessedAt", "datetimeoffset", false)]
    public void Maps_the_inbox_columns(string column, string type, bool isNullable) =>
        AssertColumn(Table("InboxMessages"), column, type, isNullable);

    [Fact]
    public void Puts_both_tables_in_the_modules_schema()
    {
        Assert.Equal(OrdersDbContext.Schema, Table("OutboxMessages").Schema);
        Assert.Equal(OrdersDbContext.Schema, Table("InboxMessages").Schema);
    }

    [Fact]
    public void Orders_the_outbox_by_a_hilo_sequence_in_the_modules_schema()
    {
        var sequence = Assert.Single(_db.Model.GetSequences());

        Assert.Equal(
            ("OutboxMessageSequence", OrdersDbContext.Schema, 100),
            (sequence.Name, sequence.Schema, sequence.IncrementBy));
        Assert.Equal(["Sequence"], Table("OutboxMessages").PrimaryKey!.Columns.Select(c => c.Name));
    }

    [Fact]
    public void Indexes_the_outbox_for_the_lease_and_the_message_ID()
    {
        var table = Table("OutboxMessages");

        var pending = Assert.Single(table.Indexes, index => index.Name == "IX_OutboxMessages_Pending");
        Assert.Equal(["OccurredAt", "Sequence"], pending.Columns.Select(c => c.Name));
        Assert.Equal("[RetryAt] IS NOT NULL", pending.Filter);
        var messageId = Assert.Single(table.Indexes, index => index.Name == "IX_OutboxMessages_MessageId");
        Assert.True(messageId.IsUnique);
    }

    [Fact]
    public void Keys_the_inbox_by_subscription_and_message()
    {
        var table = Table("InboxMessages");

        Assert.Equal(["Subscription", "MessageId"], table.PrimaryKey!.Columns.Select(c => c.Name));
        Assert.Contains(table.Indexes, index => index.Name == "IX_InboxMessages_ProcessedAt");
    }

    private ITable Table(string name) =>
        Assert.Single(_db.Model.GetRelationalModel().Tables, table => table.Name == name);

    private static void AssertColumn(ITable table, string name, string type, bool isNullable)
    {
        var column = table.FindColumn(name);
        Assert.NotNull(column);
        Assert.Equal((type, isNullable), (column.StoreType, column.IsNullable));
    }
}
