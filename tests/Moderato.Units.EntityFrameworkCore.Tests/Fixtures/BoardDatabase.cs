using Moderato.Testing.Integration;

namespace Moderato.Units.EntityFrameworkCore.Tests.Fixtures;

public sealed class BoardDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await using var db = BoardDbContext.Create(unit: null, connectionString);
        await db.Database.EnsureCreatedAsync(cancellationToken);
        db.Add(TestUnits.Workspace(TestUnits.Core));
        db.Add(TestUnits.Project(TestUnits.Studio, TestUnits.Core));
        db.Add(TestUnits.Project(TestUnits.Website, TestUnits.Core));
        await db.SaveChangesAsync(cancellationToken);
    }
}
