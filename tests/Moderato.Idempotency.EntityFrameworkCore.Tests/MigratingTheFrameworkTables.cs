using Microsoft.EntityFrameworkCore;
using Moderato.Idempotency.EntityFrameworkCore.Tests.Fixtures;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Idempotency.EntityFrameworkCore.Tests;

/// <summary>
/// The frozen scripts a module's migration runs (<c>IdempotencyTableScripts</c>, <c>OutboxTableScripts</c> of
/// <c>Moderato.Migrations</c>) create exactly the tables the EF Core packages map.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTheFrameworkTables(
    IdempotencyDatabase database
) : IClassFixture<IdempotencyDatabase>
{
    [Fact]
    public async Task The_idempotency_and_outbox_scripts_match_the_model()
    {
        await using var context = new OrdersDbContext(
            new DbContextOptionsBuilder<OrdersDbContext>().UseSqlServer(database.ConnectionString).Options);

        await SchemaAssert.MatchesModelAsync(context);
    }
}
