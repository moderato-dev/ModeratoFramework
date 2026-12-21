using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Moderato.Migrations.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Migrations.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class CreatingAMissingDatabase(
    TestSqlServer sqlServer
)
{
    private const string DropSql = """
        DECLARE @sql nvarchar(max) = N'DROP DATABASE ' + QUOTENAME(@name);
        IF DB_ID(@name) IS NOT NULL EXEC(@sql);
        """;

    [Fact]
    public async Task Local_development_creates_a_database_that_does_not_exist_yet_before_it_migrates()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        // the prefix: stale-database cleanup removes a leftover
        var name = $"{TestDatabase.NamePrefix}missing_{Guid.NewGuid():N}";
        var connectionString = new SqlConnectionStringBuilder(
            sqlServer.ConnectionString)
        { InitialCatalog = name }.ConnectionString;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["ConnectionStrings:Default"] = connectionString,
                    ["ConnectionStrings:Bus"] = "Endpoint=sb://localhost"
                })
            .Build();
        try
        {
            await ModeratoMigrator.MigrateAsync(
                configuration,
                migrator => migrator.AddBffSessions(),
                cancellationToken,
                isCreatingMissingDatabases: true);

            Assert.Equal(
                1,
                await Sql.ScalarAsync<int>(
                    connectionString,
                    "SELECT COUNT(*) FROM sys.tables WHERE SCHEMA_NAME(schema_id) = 'bff' AND name = 'VersionInfo'"));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await using var connection = new SqlConnection(sqlServer.ConnectionString);
            await connection.OpenAsync(cancellationToken);
            await using var command = new SqlCommand(DropSql, connection);
            command.Parameters.AddWithValue("@name", name);
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    [Fact]
    public async Task A_deployed_run_leaves_a_missing_database_to_the_infrastructure()
    {
        var name = $"{TestDatabase.NamePrefix}missing_{Guid.NewGuid():N}";
        var connectionString = new SqlConnectionStringBuilder(sqlServer.ConnectionString)
        {
            InitialCatalog = name,
            ConnectTimeout = 5
        }.ConnectionString;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { ["ConnectionStrings:Default"] = connectionString })
            .Build();

        await Assert.ThrowsAnyAsync<Exception>(() =>
            ModeratoMigrator.MigrateAsync(
                configuration,
                migrator => migrator.AddBffSessions(),
                TestContext.Current.CancellationToken));
    }
}
