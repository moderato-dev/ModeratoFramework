using Moderato.Modules.Audit.Infrastructure;
using Moderato.Modules.Audit.Migrations;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Audit.Tests;

/// <summary>
/// The app's Migrator migrates the audit module from its package (<c>AuditMigrations.MigrateUp</c>), with its own
/// history <c>audit.VersionInfo</c>; the schema it creates is exactly what the module's DbContext maps.
/// </summary>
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
        Assert.Equal(1, await database.ScalarAsync<int>("SELECT COUNT(*) FROM audit.VersionInfo"));

    [Fact]
    public async Task A_second_run_applies_nothing()
    {
        AuditMigrations.MigrateUp(database.ConnectionString);

        Assert.Equal(1, await database.ScalarAsync<int>("SELECT COUNT(*) FROM audit.VersionInfo"));
    }
}
