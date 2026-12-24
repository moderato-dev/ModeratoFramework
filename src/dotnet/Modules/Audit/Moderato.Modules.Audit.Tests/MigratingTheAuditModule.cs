using Moderato.Modules.Audit.Contracts;
using Moderato.Modules.Audit.Infrastructure;
using Moderato.Modules.Audit.Migrations;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class MigratingTheAuditModule(
    AuditDatabase database
) : IClassFixture<AuditDatabase>,
    IAsyncLifetime
{
    private AuditApp _app = null!;

    public async ValueTask InitializeAsync() => _app = await AuditApp.StartAsync(database.ConnectionString);

    public ValueTask DisposeAsync() => _app.DisposeAsync();

    [Fact]
    public async Task The_migrated_schema_matches_the_audit_model() =>
        await SchemaAssert.MatchesModelAsync<AuditDbContext>(_app.Services);

    [Fact]
    public async Task The_module_keeps_its_own_history() =>
        Assert.Equal(3, await database.ScalarAsync<int>("SELECT COUNT(*) FROM audit.VersionInfo"));

    [Fact]
    public async Task A_record_from_before_the_origin_columns_stays_readable()
    {
        // As stored before: only the columns of version 1.
        await database.ScalarAsync<int>("""
            INSERT INTO audit.AuditRecords (
                RecordId, TenantId, ScopeId, ScopeKey, ScopeParameters, OccurredAt, Module, EntityType, EntityId, Action, Changes)
            VALUES (
                NEWID(), @tenant, NEWID(), 'audit.unscoped', '{}', SYSUTCDATETIME(), 'notes', 'note', 'old', 'created', '[]');
            SELECT 1;
            """, ("@tenant", Guid.Parse(TestTenants.Acme)));
        using var client = _app.CreateAuditor(TestTenants.Acme);

        using var response = await client.QueryAsJsonAsync(
            new Uri("/api/moderato/audit/records", UriKind.Relative),
            new AuditRecordsQuery { EntityId = "old" },
            TestContext.Current.CancellationToken);

        var record = Assert.Single(
            (await response.ReadPageAsync<AuditRecordItem>(TestContext.Current.CancellationToken)).Items);
        Assert.Null(record.Application);
        Assert.Empty(record.Extensions);
    }

    [Fact]
    public async Task A_second_run_applies_nothing()
    {
        AuditMigrations.MigrateUp(database.ConnectionString);

        Assert.Equal(3, await database.ScalarAsync<int>("SELECT COUNT(*) FROM audit.VersionInfo"));
    }
}
