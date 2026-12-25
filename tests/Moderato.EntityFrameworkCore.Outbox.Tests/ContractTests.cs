using Microsoft.Extensions.Time.Testing;
using Moderato.EntityFrameworkCore.Outbox.Tests.Fixtures;
using Moderato.Messaging.Contract;

namespace Moderato.EntityFrameworkCore.Outbox.Tests;

/// <summary>The EF Core outbox store passes the outbox store contract on SQL Server.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AnEntityFrameworkOutboxStore(
    OutboxDatabase database
) : OutboxStoreContract,
    IClassFixture<OutboxDatabase>
{
    protected override async Task<IOutboxStoreFixture> CreateFixtureAsync(FakeTimeProvider time)
    {
        await database.Database.ResetAsync(cancellationToken: TestContext.Current.CancellationToken);
        return database.CreateOrdersStores(time);
    }
}

/// <summary>The EF Core dead letters pass the dead letters contract on SQL Server.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AnEntityFrameworkDeadLettersPort(
    OutboxDatabase database
) : DeadLettersContract,
    IClassFixture<OutboxDatabase>
{
    protected override async Task<IDeadLettersFixture> CreateFixtureAsync(FakeTimeProvider time)
    {
        await database.Database.ResetAsync(cancellationToken: TestContext.Current.CancellationToken);
        return database.CreateOrdersStores(time);
    }
}

/// <summary>The EF Core inbox store passes the inbox store contract on SQL Server.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AnEntityFrameworkInboxStore(
    OutboxDatabase database
) : InboxStoreContract,
    IClassFixture<OutboxDatabase>
{
    protected override async Task<IInboxStoreFixture> CreateFixtureAsync()
    {
        await database.Database.ResetAsync(cancellationToken: TestContext.Current.CancellationToken);
        return database.CreateOrdersStores(new FakeTimeProvider());
    }
}
