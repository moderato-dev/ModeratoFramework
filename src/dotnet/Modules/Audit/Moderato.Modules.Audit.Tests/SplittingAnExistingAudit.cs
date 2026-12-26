using Moderato.Modules.Audit.Migrations;
using Moderato.Modules.Audit.Tests.Fixtures;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class SplittingAnExistingAudit(
    AuditDatabaseBeforeTheOrigin database
) : IClassFixture<AuditDatabaseBeforeTheOrigin>
{
    [Fact]
    public async Task Every_stored_record_moves_to_the_period_of_its_month()
    {
        var connectionString = database.Database.ConnectionString;
        await Sql.ExecuteAsync(connectionString, $"""
            INSERT INTO audit.AuditRecords (
                RecordId, TenantId, ScopeId, ScopeKey, ScopeParameters, OccurredAt, Module, EntityType, EntityId, Action, Changes)
            SELECT NEWID(), '{TestTenants.Globex}', NEWID(), 'audit.unscoped', N'{"{}"}',
                DATEADD(month, -(value % 15), SYSUTCDATETIME()), 'notes', 'note', CAST(value AS nvarchar(20)), 'created', '[]'
            FROM GENERATE_SERIES(1, 300);
            """, TestContext.Current.CancellationToken);
        var before = await StoredAsync();

        AuditMigrations.MigrateUp(connectionString);

        Assert.Equal(before, await StoredAsync());
        Assert.Equal(15, await Sql.ScalarAsync<int>(connectionString, $"""
            SELECT COUNT(DISTINCT $PARTITION.AuditRecordsPerMonth(OccurredAt)) FROM audit.AuditRecords
            WHERE TenantId = '{TestTenants.Globex}'
            """));
    }

    private Task<string> StoredAsync() =>
        Sql.ScalarAsync<string>(database.Database.ConnectionString, $"""
            SELECT CONCAT(COUNT(*), ':', CHECKSUM_AGG(CHECKSUM(Sequence, RecordId, ScopeId, OccurredAt, EntityId, Action, Changes)))
            FROM audit.AuditRecords WHERE TenantId = '{TestTenants.Globex}'
            """);
}
