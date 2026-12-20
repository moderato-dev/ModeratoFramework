using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Moderato.Modules.Audit.Migrations;
using Moderato.Testing.Integration;
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests;

/// <summary>
/// Local development starts from an empty SQL Server: the Migrator (<c>isCreatingMissingDatabases</c>) creates the app's
/// database before it migrates it.
/// </summary>
[Trait("Category", "slow")]
public sealed class CreatingAMissingDatabase(TestSqlServer sqlServer)
{
    [Fact]
    public async Task The_Migrator_creates_a_database_that_does_not_exist_yet_and_migrates_it()
    {
        var cancellationToken = TestContext.Current.CancellationToken;
        var name = $"{TestDatabase.NamePrefix}missing_{Guid.NewGuid():N}";   // the prefix: stale-database cleanup removes a leftover
        var connectionString = new SqlConnectionStringBuilder(sqlServer.ConnectionString) { InitialCatalog = name }.ConnectionString;
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [ConfigurationPath.Combine(DatabaseMigrations.ConnectionStringsSection, DatabaseMigrations.DefaultConnectionStringName)] = connectionString })
            .Build();
        try
        {
            await DatabaseMigrations.RunAsync(configuration, cancellationToken, isCreatingMissingDatabases: true);

            await using var connection = await OpenServerAsync(cancellationToken);
            await using var command = Command(connection, name);
            command.CommandText = DatabaseIdSql;
            Assert.IsNotType<DBNull>(await command.ExecuteScalarAsync(cancellationToken));
            command.CommandText = AuditHistoryIdSql;
            Assert.IsNotType<DBNull>(await command.ExecuteScalarAsync(cancellationToken));
        }
        finally
        {
            SqlConnection.ClearAllPools();
            await using var connection = await OpenServerAsync(cancellationToken);
            await using var command = Command(connection, name);
            command.CommandText = DropSql;
            await command.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private const string DatabaseIdSql = "SELECT DB_ID(@name);";
    private const string AuditHistoryIdSql = "SELECT OBJECT_ID(QUOTENAME(@name) + N'.' + QUOTENAME(@schema) + N'.VersionInfo');";
    private const string DropSql = """
        DECLARE @sql nvarchar(max) = N'DROP DATABASE ' + QUOTENAME(@name);
        IF DB_ID(@name) IS NOT NULL EXEC(@sql);
        """;

    private async Task<SqlConnection> OpenServerAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(sqlServer.ConnectionString);
        await connection.OpenAsync(cancellationToken);
        return connection;
    }

    private static SqlCommand Command(SqlConnection connection, string name)
    {
        var command = connection.CreateCommand();
        command.Parameters.AddWithValue("@name", name);
        command.Parameters.AddWithValue("@schema", AuditMigrations.Schema);
        return command;
    }
}
