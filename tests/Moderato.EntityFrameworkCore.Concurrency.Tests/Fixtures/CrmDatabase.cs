using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Concurrency.Tests.Fixtures;

/// <summary>A database with the CRM schema, created from the model.</summary>
public sealed class CrmDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public CrmDbContext CreateContext() => CrmDbContext.Create(Database.ConnectionString);

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var db = CrmDbContext.Create(connectionString);
        await db.Database.EnsureCreatedAsync(cancellationToken);
    }
}
