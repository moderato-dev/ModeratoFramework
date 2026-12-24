using Moderato.Testing.Integration;

namespace Moderato.EntityFrameworkCore.Units.Tests.Fixtures;

public sealed class BoardDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var db = BoardDbContext.Create(unit: null, connectionString);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        db.Add(new Workspace { Id = TestUnits.Core });
        db.Add(new Project { Id = TestUnits.Studio, ParentId = TestUnits.Core });
        db.Add(new Project { Id = TestUnits.Website, ParentId = TestUnits.Core });
        await db.SaveChangesAsync(cancellationToken);
    }
}
