using Moderato.Testing.Integration;

namespace Moderato.StronglyTypedValues.EntityFrameworkCore.Tests.Fixtures;

/// <summary>A database with the shop schema, created from the model.</summary>
public sealed class ShopDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public ShopDbContext CreateContext() => ShopDbContext.Create(Database.ConnectionString);

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var db = ShopDbContext.Create(connectionString);
        await db.Database.EnsureCreatedAsync(cancellationToken);
    }
}
