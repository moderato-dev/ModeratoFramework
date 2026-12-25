using System.Transactions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;
using Moderato.Messaging;

namespace Moderato.EntityFrameworkCore.Outbox.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class StagingMessagesInTheCallersTransaction(
    OutboxDatabase database
) : IClassFixture<OutboxDatabase>,
    IAsyncDisposable
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly CountingOutboxSignal _signal = new();
    private OrdersStores? _stores;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private OrdersStores Stores => _stores ??= database.CreateOrdersStores(new FakeTimeProvider(Now), _signal);

    public async ValueTask DisposeAsync()
    {
        if (_stores is not null)
            await _stores.DisposeAsync();
    }

    [Fact]
    public async Task Commits_the_aggregate_and_its_message_in_one_SaveChanges()
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        db.Orders.Add(new OrderRow { Id = 101, Amount = 12.5m });
        outbox.Append(message);

        await db.SaveChangesAsync(Token);

        Assert.Equal(1, await CountOrdersAsync(101));
        Assert.Equal(1, await CountMessagesAsync(message.MessageId));
    }

    [Fact]
    public async Task The_unit_of_work_of_the_outbox_stores_what_was_published()
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        outbox.Append(message);

        await Stores.UnitOfWorkOf(db).SaveAsync(Token);

        Assert.Equal(1, await CountMessagesAsync(message.MessageId));
    }

    [Fact]
    public async Task A_unit_of_work_that_failed_to_save_leaves_nothing_for_the_next_save()
    {
        await Sql.ExecuteAsync(database.ConnectionString, "INSERT orders.Orders (Id, Amount) VALUES (140, 1)", Token);
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var (failed, next) = (Envelope(), Envelope());
        db.Orders.Add(new OrderRow { Id = 140, Amount = 2m });   // duplicate key: the save fails
        outbox.Append(failed);
        var unitOfWork = Stores.UnitOfWorkOf(db);
        await Assert.ThrowsAsync<DbUpdateException>(() => unitOfWork.SaveAsync(Token));

        outbox.Append(next);
        await unitOfWork.SaveAsync(Token);

        Assert.Equal(0, await CountMessagesAsync(failed.MessageId));
        Assert.Equal(1, await CountMessagesAsync(next.MessageId));
    }

    [Fact]
    public async Task Persists_neither_the_aggregate_nor_the_message_when_the_save_fails()
    {
        await Sql.ExecuteAsync(database.ConnectionString, "INSERT orders.Orders (Id, Amount) VALUES (102, 1)", Token);
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        db.Orders.Add(new OrderRow { Id = 102, Amount = 2m });   // duplicate key: the save fails
        db.Orders.Add(new OrderRow { Id = 103, Amount = 3m });
        outbox.Append(message);

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));

        Assert.Equal(0, await CountOrdersAsync(103));
        Assert.Equal(0, await CountMessagesAsync(message.MessageId));
    }

    [Fact]
    public async Task Shows_the_relay_nothing_before_the_commit()
    {
        var (_, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        outbox.Append(message);

        var leased = await Stores.OpenStore().LeaseBatchAsync(100, TimeSpan.FromMinutes(1), Token);

        Assert.DoesNotContain(leased, m => m.Envelope.MessageId == message.MessageId);
    }

    [Fact]
    public async Task Nudges_the_relay_after_a_save_that_appended()
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        outbox.Append(Envelope());
        outbox.Append(Envelope());

        await db.SaveChangesAsync(Token);

        Assert.Equal(1, _signal.Count);
    }

    [Fact]
    public async Task Does_not_nudge_the_relay_after_a_save_without_messages()
    {
        var (db, _, _) = Stores.OpenUnitOfWork();
        db.Orders.Add(new OrderRow { Id = 104, Amount = 4m });

        await db.SaveChangesAsync(Token);

        Assert.Equal(0, _signal.Count);
    }

    [Fact]
    public async Task Does_not_nudge_the_relay_after_a_failed_save()
    {
        await Sql.ExecuteAsync(database.ConnectionString, "INSERT orders.Orders (Id, Amount) VALUES (105, 1)", Token);
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        db.Orders.Add(new OrderRow { Id = 105, Amount = 5m });
        outbox.Append(Envelope());

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));

        Assert.Equal(0, _signal.Count);
    }

    [Fact]
    public async Task Nudges_the_relay_only_when_the_callers_transaction_commits()
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        await using var transaction = await db.Database.BeginTransactionAsync(Token);
        outbox.Append(Envelope());
        await db.SaveChangesAsync(Token);
        Assert.Equal(0, _signal.Count);

        await transaction.CommitAsync(Token);

        Assert.Equal(1, _signal.Count);
    }

    [Fact]
    public async Task Does_not_nudge_the_relay_when_the_callers_transaction_rolls_back()
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        await using var transaction = await db.Database.BeginTransactionAsync(Token);
        outbox.Append(message);
        await db.SaveChangesAsync(Token);

        await transaction.RollbackAsync(Token);

        Assert.Equal(0, _signal.Count);
        Assert.Equal(0, await CountMessagesAsync(message.MessageId));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Nudges_the_relay_only_when_the_ambient_transaction_commits(bool isCommitted)
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        using (var transaction = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled))
        {
            outbox.Append(message);
            await db.SaveChangesAsync(Token);
            Assert.Equal(0, _signal.Count);
            if (isCommitted)
                transaction.Complete();
        }

        Assert.Equal(isCommitted ? 1 : 0, _signal.Count);
        Assert.Equal(isCommitted ? 1 : 0, await CountMessagesAsync(message.MessageId));
    }

    [Fact]
    public async Task The_relay_still_leases_on_a_pooled_connection_that_a_serializable_transaction_left_behind()
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        using (var transaction = new TransactionScope(TransactionScopeAsyncFlowOption.Enabled))
        {
            outbox.Append(message);
            await db.SaveChangesAsync(Token);
            transaction.Complete();
        }

        var leased = await Stores.OpenStore().LeaseBatchAsync(100, TimeSpan.FromMinutes(1), Token);

        Assert.Contains(leased, m => m.Envelope.MessageId == message.MessageId);
    }

    [Fact]
    public async Task Stores_a_message_once_when_the_caller_saves_again()
    {
        var (db, outbox, _) = Stores.OpenUnitOfWork();
        var message = Envelope();
        outbox.Append(message);
        await db.SaveChangesAsync(Token);

        db.Orders.Add(new OrderRow { Id = 106, Amount = 6m });
        await db.SaveChangesAsync(Token);

        Assert.Equal(1, await CountMessagesAsync(message.MessageId));
        Assert.Equal(1, _signal.Count);
    }

    private Task<int> CountOrdersAsync(long id) =>
        Sql.ScalarAsync<int>(
            database.ConnectionString,
            "SELECT COUNT(*) FROM orders.Orders WHERE Id = @id",
            ("@id", id));

    private Task<int> CountMessagesAsync(Guid messageId) =>
        Sql.ScalarAsync<int>(
            database.ConnectionString,
            "SELECT COUNT(*) FROM orders.OutboxMessages WHERE MessageId = @id",
            ("@id", messageId));

    private static MessageEnvelope Envelope() => new()
    {
        MessageId = Guid.CreateVersion7(Now),
        Type = "orders.order-placed.v1",
        Source = "orders",
        OccurredAt = Now,
        Body = """{"orderId":1,"amount":1}"""u8.ToArray(),
    };
}
