using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Querying.Tests.Fixtures;

public sealed class ShopDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public ShopDbContext CreateContext() => ShopDbContext.Create(Database.ConnectionString);

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var db = ShopDbContext.Create(connectionString);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        db.Products.AddRange(
            Enumerable.Range(1, 7).Select(i => new ProductRow { Name = $"Product {i}", PriceInCents = i * 100 }));
        await db.SaveChangesAsync(cancellationToken);
    }
}

[CollectionDefinition(Name)]
public sealed class SqlServerTests : ICollectionFixture<TestSqlServer>
{
    public const string Name = "SqlServer";
}
