using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Idempotency.EntityFrameworkCore.Tests.Fixtures;
using Moderato.Messaging;
using Moderato.Messaging.InProcess;

namespace Moderato.Idempotency.EntityFrameworkCore.Tests;

/// <summary>
/// Expired keys and old inbox rows go by themselves: the module registers its stores and nothing else.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class CleaningUpWithoutAJob(
    IdempotencyDatabase database
) : IClassFixture<IdempotencyDatabase>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 27, 9, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Patience = TimeSpan.FromSeconds(30);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Expired_keys_and_old_inbox_rows_go_and_valid_ones_stay()
    {
        await Sql.ExecuteAsync(
            database.ConnectionString,
            """
            INSERT INTO orders.IdempotencyRecords (Id, Endpoint, IdempotencyKey, RequestHash, ExpiresAt) VALUES
                (REPLICATE('0', 64), 'POST /orders', 'expired', 'hash', '2026-12-27T08:00:00+00:00'),
                (REPLICATE('1', 64), 'POST /orders', 'valid', 'hash', '2027-12-27T09:00:00+00:00');
            INSERT INTO orders.InboxMessages (Subscription, MessageId, ProcessedAt) VALUES
                ('old', NEWID(), '2026-11-26T09:00:00+00:00'),
                ('recent', NEWID(), '2026-12-27T09:00:00+00:00');
            """,
            Token);
        var time = new FakeTimeProvider(Now);
        using var host = Build(time);
        await host.StartAsync(Token);

        await PassTimeUntilOneIsLeftAsync(time, "orders.IdempotencyRecords");
        await PassTimeUntilOneIsLeftAsync(time, "orders.InboxMessages");
        Assert.Equal(
            "valid recent",
            await Sql.ScalarAsync<string>(
                database.ConnectionString,
                """
                SELECT CONCAT((SELECT IdempotencyKey FROM orders.IdempotencyRecords), ' ',
                    (SELECT Subscription FROM orders.InboxMessages))
                """));
        await host.StopAsync(Token);
    }

    private IHost Build(FakeTimeProvider time)
    {
        var builder = Host.CreateEmptyApplicationBuilder(new HostApplicationBuilderSettings());
        builder.Services.AddSingleton<TimeProvider>(time);
        builder.Services.AddDbContext<OrdersDbContext>(options => options.UseSqlServer(database.ConnectionString));
        builder.Services.AddMessaging(
            OrdersDbContext.Module,
            messaging => messaging.UseEntityFrameworkOutbox<OrdersDbContext>());
        builder.AddModeratoMessaging(
            messaging => messaging.UseInProcess().ConfigureRelay(options => options.IsEnabled = false));
        builder.Services.AddEntityFrameworkIdempotency<OrdersDbContext>(OrdersDbContext.Module);
        return builder.Build();
    }

    private async Task PassTimeUntilOneIsLeftAsync(FakeTimeProvider time, string table)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Token);
        timeout.CancelAfter(Patience);
        while (await Sql.CountCommittedAsync(database.ConnectionString, table) != 1)
        {
            time.Advance(TimeSpan.FromMinutes(10));
            await Task.Delay(TimeSpan.FromMilliseconds(50), timeout.Token);
        }
    }
}
