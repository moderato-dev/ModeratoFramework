using Moderato.MultiTenancy.Primitives;
using Moderato.Testing.Integration;

namespace Moderato.MultiTenancy.EntityFrameworkCore.Tests.Fixtures;

/// <summary>A database with the notes schema, created from the model.</summary>
public sealed class NotesDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public NotesDbContext CreateContext(TenantId? tenantId) =>
        NotesDbContext.Create(tenantId, Database.ConnectionString);

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var db = NotesDbContext.Create(tenantId: null, connectionString);
        await db.Database.EnsureCreatedAsync(cancellationToken);
    }
}
