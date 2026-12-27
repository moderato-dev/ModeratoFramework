using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Outbox.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class RecordingDeliveriesInTheInbox(
    OutboxDatabase database
) : IClassFixture<OutboxDatabase>,
    IAsyncDisposable
{
    private const string Subscription = "orders.payments.payment-succeeded.v1";
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeTimeProvider _time = new(Now);
    private OrdersStores? _stores;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private OrdersStores Stores => _stores ??= database.CreateOrdersStores(_time);

    public async ValueTask DisposeAsync()
    {
        if (_stores is not null)
            await _stores.DisposeAsync();
    }

    [Fact]
    public async Task Commits_the_inbox_row_with_the_handlers_own_save()
    {
        var messageId = Guid.CreateVersion7(Now);
        var (db, _, inbox) = Stores.OpenUnitOfWork();
        Assert.True(await inbox.TryBeginAsync(Subscription, messageId, Token));
        db.Orders.Add(new OrderRow { Id = 201, Amount = 1m });

        await db.SaveChangesAsync(Token);

        Assert.False(await Stores.OpenInbox().TryBeginAsync(Subscription, messageId, Token));
        Assert.Equal(1, await CountInboxRowsAsync(messageId));
    }

    [Fact]
    public async Task Changes_nothing_on_complete_after_the_handler_saved()
    {
        var messageId = Guid.CreateVersion7(Now);
        var (db, _, inbox) = Stores.OpenUnitOfWork();
        await inbox.TryBeginAsync(Subscription, messageId, Token);
        db.Orders.Add(new OrderRow { Id = 202, Amount = 1m });
        await db.SaveChangesAsync(Token);

        await inbox.CompleteAsync(Subscription, messageId, Token);

        Assert.Equal(1, await CountInboxRowsAsync(messageId));
    }

    [Fact]
    public async Task Forgets_the_delivery_when_the_handlers_save_fails()
    {
        await Sql.ExecuteAsync(database.ConnectionString, "INSERT orders.Orders (Id, Amount) VALUES (203, 1)", Token);
        var messageId = Guid.CreateVersion7(Now);
        var (db, _, inbox) = Stores.OpenUnitOfWork();
        await inbox.TryBeginAsync(Subscription, messageId, Token);
        db.Orders.Add(new OrderRow { Id = 203, Amount = 2m });

        await Assert.ThrowsAsync<DbUpdateException>(() => db.SaveChangesAsync(Token));

        Assert.True(await Stores.OpenInbox().TryBeginAsync(Subscription, messageId, Token));
    }

    [Fact]
    public async Task Stores_only_the_inbox_row_on_complete_when_the_handler_saved_nothing()
    {
        var messageId = Guid.CreateVersion7(Now);
        var (db, _, inbox) = Stores.OpenUnitOfWork();
        await inbox.TryBeginAsync(Subscription, messageId, Token);
        db.Orders.Add(new OrderRow { Id = 204, Amount = 1m });   // staged by a handler that forgot to save

        await inbox.CompleteAsync(Subscription, messageId, Token);

        Assert.Equal(1, await CountInboxRowsAsync(messageId));
        Assert.Equal(
            0,
            await Sql.ScalarAsync<int>(database.ConnectionString, "SELECT COUNT(*) FROM orders.Orders WHERE Id = 204"));
    }

    [Fact]
    public async Task Fails_the_save_of_a_concurrent_duplicate_which_then_is_a_duplicate()
    {
        var messageId = Guid.CreateVersion7(Now);
        var (first, _, firstInbox) = Stores.OpenUnitOfWork();
        var (second, _, secondInbox) = Stores.OpenUnitOfWork();
        Assert.True(await firstInbox.TryBeginAsync(Subscription, messageId, Token));
        Assert.True(await secondInbox.TryBeginAsync(Subscription, messageId, Token));
        first.Orders.Add(new OrderRow { Id = 205, Amount = 1m });
        second.Orders.Add(new OrderRow { Id = 206, Amount = 1m });

        await first.SaveChangesAsync(Token);
        await Assert.ThrowsAsync<DbUpdateException>(() => second.SaveChangesAsync(Token));

        Assert.False(await Stores.OpenInbox().TryBeginAsync(Subscription, messageId, Token));
        Assert.Equal(
            0,
            await Sql.ScalarAsync<int>(database.ConnectionString, "SELECT COUNT(*) FROM orders.Orders WHERE Id = 206"));
    }

    [Fact]
    public async Task Deletes_inbox_rows_processed_before_the_retention_cutoff()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var old = Guid.CreateVersion7(Now);
        var recent = Guid.CreateVersion7(Now);
        await CompleteAsync(old);
        _time.Advance(TimeSpan.FromDays(31));
        await CompleteAsync(recent);
        var (db, _, _) = Stores.OpenUnitOfWork();

        var deleted = await db.DeleteInboxMessagesProcessedBeforeAsync(
            _time.GetUtcNow().AddDays(-30),
            batchSize: 1,
            Token);

        Assert.Equal(1, deleted);
        Assert.Equal(0, await CountInboxRowsAsync(old));
        Assert.Equal(1, await CountInboxRowsAsync(recent));
    }

    private async Task CompleteAsync(Guid messageId)
    {
        var inbox = Stores.OpenInbox();
        await inbox.TryBeginAsync(Subscription, messageId, Token);
        await inbox.CompleteAsync(Subscription, messageId, Token);
    }

    private Task<int> CountInboxRowsAsync(Guid messageId) =>
        Sql.ScalarAsync<int>(
            database.ConnectionString,
            "SELECT COUNT(*) FROM orders.InboxMessages WHERE MessageId = @id",
            ("@id", messageId));
}
