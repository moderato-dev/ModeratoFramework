using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.Idempotency.Tests.Fixtures;
using Moderato.Idempotency.Abstractions;

namespace Moderato.EntityFrameworkCore.Idempotency.Tests;

/// <summary>
/// The module's retention job: expired records are absent for the store already; this removes them in batches.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class DeletingExpiredRecords(
    IdempotencyDatabase database
) : IClassFixture<IdempotencyDatabase>
{
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Deletes_every_expired_record_in_batches_and_keeps_the_others()
    {
        await database.Database.ResetAsync(cancellationToken: Token);
        var time = new FakeTimeProvider(Now);
        await using var stores = new OrdersIdempotency(database.ConnectionString, time);
        for (var i = 0; i < 5; i++)
            await CompleteAsync(stores, $"old-{i}", expiresAt: Now.AddHours(1));
        await CompleteAsync(stores, "fresh", expiresAt: Now.AddHours(3));
        var store = stores.OpenStore();

        var deleted = await stores.DbOf(store).DeleteExpiredIdempotencyRecordsAsync(
            Now.AddHours(2),
            batchSize: 2,
            Token);

        Assert.Equal(5, deleted);
        Assert.Equal(1, await Sql.CountCommittedAsync(database.ConnectionString, "orders.IdempotencyRecords"));
    }

    private static async Task CompleteAsync(OrdersIdempotency stores, string key, DateTimeOffset expiresAt)
    {
        var store = stores.OpenStore();
        var scoped = new IdempotencyKey(
            Guid.Parse(TestTenants.Acme),
            "user-1",
            "POST /orders",
            key + Guid.CreateVersion7().ToString("N"));
        Assert.Equal(
            IdempotencyClaimStatus.Claimed,
            (await store.BeginAsync(new IdempotencyRequest(scoped, "hash", expiresAt), Token)).Status);
        await store.CompleteAsync(
            scoped,
            new IdempotentResponse(201, new Dictionary<string, string>(), "{}"u8.ToArray()),
            Token);
    }
}
