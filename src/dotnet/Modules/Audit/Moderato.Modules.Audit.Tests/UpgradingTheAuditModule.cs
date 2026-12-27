using FluentMigrator.Runner;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Migrations;
using Moderato.Modules.Audit.Contracts.Queries;
using Moderato.Modules.Audit.Contracts.Responses;
using Moderato.Modules.Audit.Infrastructure.Database;
using Moderato.Modules.Audit.Migrations;
using Moderato.Modules.Audit.Tests.Fixtures;
using Moderato.Testing.Integration;
using Moderato.Testing.Integration.EntityFrameworkCore;

namespace Moderato.Modules.Audit.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class UpgradingTheAuditModule(
    AuditDatabaseBeforeTheOrigin database
) : IClassFixture<AuditDatabaseBeforeTheOrigin>
{
    [Fact]
    public async Task Records_from_before_the_origin_and_the_categories_stay_readable()
    {
        await Sql.ExecuteAsync(database.Database.ConnectionString, $"""
            INSERT INTO audit.AuditRecords (
                RecordId, TenantId, ScopeId, ScopeKey, ScopeParameters, OccurredAt, Module, EntityType, EntityId, Action, Changes)
            SELECT NEWID(), '{TestTenants.Acme}', NEWID(), 'audit.unscoped', N'{"{}"}', SYSUTCDATETIME(), 'notes', 'note', 'old', Action, '[]'
            FROM (VALUES ('created'), ('read')) AS Actions (Action);
            """, TestContext.Current.CancellationToken);

        AuditMigrations.MigrateUp(database.Database.ConnectionString);

        await using var app = await AuditApp.StartAsync(database.Database.ConnectionString);
        await SchemaAssert.MatchesModelAsync<AuditDbContext>(app.Services);
        using var client = app.CreateAuditor(TestTenants.Acme);
        using var response = await client.QueryAsJsonAsync(
            new Uri("/api/moderato/audit/records", UriKind.Relative),
            new AuditRecordsQuery { EntityId = "old" },
            TestContext.Current.CancellationToken);
        var records = (await response.ReadPageAsync<AuditRecordItem>(TestContext.Current.CancellationToken)).Items;
        Assert.Equal(
            ["created change", "read read"],
            records.Select(record => $"{record.Action} {record.Category}").Order(StringComparer.Ordinal));
        Assert.All(records, record => Assert.Null(record.Application));
        Assert.All(records, record => Assert.Empty(record.Extensions));
    }
}

// The audit tables as they were before #314 and #315.
public sealed class AuditDatabaseBeforeTheOrigin(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    private const long LastVersionBefore = 2026_12_23_0001;

    protected override async Task MigrateAsync(string connectionString, CancellationToken cancellationToken)
    {
        await Sql.ExecuteAsync(connectionString, "CREATE SCHEMA audit;", cancellationToken);
        await using var services = new ServiceCollection()
            .AddFluentMigratorCore()
            .ConfigureRunner(runner => runner
                .AddSqlServer()
                .WithGlobalConnectionString(connectionString)
                .ScanIn(typeof(AuditMigrations).Assembly).For.Migrations())
            .AddScoped<IVersionTableMetaData>(_ => new ModuleVersionTable(AuditMigrations.Schema))
            .BuildServiceProvider();
        await using var scope = services.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp(LastVersionBefore);
    }
}
