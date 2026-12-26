using Microsoft.Extensions.Time.Testing;
using Moderato.Idempotency.AspNetCore.Contract;
using Moderato.Idempotency.EntityFrameworkCore.Tests.Fixtures;

namespace Moderato.Idempotency.EntityFrameworkCore.Tests;

/// <summary>The EF Core store passes the store contract and its transactional part on SQL Server.</summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class AnEntityFrameworkIdempotencyStore(
    IdempotencyDatabase database
) : TransactionalIdempotencyStoreContract,
    IClassFixture<IdempotencyDatabase>
{
    protected override Task<ITransactionalIdempotencyStoreFixture> CreateTransactionalFixtureAsync(
        FakeTimeProvider time) =>
        Task.FromResult<ITransactionalIdempotencyStoreFixture>(new OrdersIdempotency(database.ConnectionString, time));
}
