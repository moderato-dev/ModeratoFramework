using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Data.SqlClient;

namespace Moderato.Testing.Integration;

/// <summary>
/// A database for one test class: created empty, migrated, dropped on dispose. Never shared between classes.
/// Create it with <see cref="TestSqlServer.CreateDatabaseAsync"/> or use <see cref="DatabaseFixture"/>.
/// </summary>
public sealed class TestDatabase : IAsyncDisposable
{
    /// <summary>Every test database name starts with this; stale-database cleanup only touches these.</summary>
    public const string NamePrefix = "moderato_test_";

    private const int MaxNameLength = 128;
    private const int SuffixLength = 12;

    private const string CreateSql = """
        DECLARE @sql nvarchar(max) = N'CREATE DATABASE ' + QUOTENAME(@name);
        EXEC sp_executesql @sql;
        """;

    // Azure SQL Database (engine edition 5) has no SINGLE_USER; it drops a database with open sessions anyway.
    private const string DropSql = """
        IF DB_ID(@name) IS NOT NULL
        BEGIN
            DECLARE @sql nvarchar(max) = N'';
            IF CAST(SERVERPROPERTY('EngineEdition') AS int) <> 5
                SET @sql = N'ALTER DATABASE ' + QUOTENAME(@name) + N' SET SINGLE_USER WITH ROLLBACK IMMEDIATE; ';
            SET @sql += N'DROP DATABASE ' + QUOTENAME(@name) + N';';
            EXEC sp_executesql @sql;
        END
        """;

    private const string StaleSql = """
        SELECT name FROM sys.databases
        WHERE name LIKE @pattern ESCAPE N'\' AND create_date <= DATEADD(second, -@seconds, GETDATE());
        """;

    // Deletes all rows except in kept tables and temporal history tables; constraints are re-checked afterwards.
    private const string ResetSql = """
        SET XACT_ABORT ON;
        DECLARE @tables TABLE (name nvarchar(400) NOT NULL);
        INSERT @tables
        SELECT QUOTENAME(s.name) + N'.' + QUOTENAME(t.name)
        FROM sys.tables t JOIN sys.schemas s ON s.schema_id = t.schema_id
        WHERE t.is_ms_shipped = 0 AND t.temporal_type <> 1
          AND NOT EXISTS (SELECT 1 FROM OPENJSON(@keep) k WHERE k.value = t.name OR k.value = s.name + N'.' + t.name);
        DECLARE @disable nvarchar(max), @delete nvarchar(max), @enable nvarchar(max);
        SELECT @disable = STRING_AGG(CAST(N'ALTER TABLE ' + name + N' NOCHECK CONSTRAINT ALL;' AS nvarchar(max)), N' '),
               @delete = STRING_AGG(CAST(N'DELETE FROM ' + name + N';' AS nvarchar(max)), N' '),
               @enable = STRING_AGG(CAST(N'ALTER TABLE ' + name + N' WITH CHECK CHECK CONSTRAINT ALL;' AS nvarchar(max)), N' ')
        FROM @tables;
        IF @delete IS NOT NULL
        BEGIN
            BEGIN TRANSACTION;
            EXEC sp_executesql @disable;
            EXEC sp_executesql @delete;
            EXEC sp_executesql @enable;
            COMMIT;
        END
        """;

    private readonly string _serverConnectionString;

    private TestDatabase(string serverConnectionString, string name)
    {
        _serverConnectionString = serverConnectionString;
        Name = name;
        ConnectionString = new SqlConnectionStringBuilder(serverConnectionString)
        {
            InitialCatalog = name
        }.ConnectionString;
    }

    /// <summary>
    /// Test databases older than this are left over from crashed runs and dropped at the start of a run.
    /// </summary>
    public static TimeSpan StaleAfter { get; } = TimeSpan.FromHours(2);

    /// <summary>
    /// The database name: <see cref="NamePrefix"/>, the test class name, a random suffix; at most 128 characters.
    /// </summary>
    public string Name { get; }

    /// <summary>The connection string of this database; give it to the app under test.</summary>
    public string ConnectionString { get; }

    /// <summary>
    /// Deletes every row, keeping the schema and the rows of <paramref name="keepTables"/> (e.g. reference data seeded
    /// by a migration). For tests that assert on whole tables (counts, lists); tests that only touch their own rows
    /// need no reset.
    /// </summary>
    /// <param name="keepTables">Tables whose rows stay, as <c>name</c> (any schema) or <c>schema.name</c>.</param>
    /// <param name="cancellationToken">Cancels the reset; it runs in one transaction.</param>
    /// <returns>A task that completes when the rows are gone.</returns>
    public async Task ResetAsync(IEnumerable<string>? keepTables = null, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqlConnection(ConnectionString);
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        await using var command = new SqlCommand(ResetSql, connection);
        command.Parameters.AddWithValue("@keep", JsonSerializer.Serialize(keepTables?.ToArray() ?? []));
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Drops the database, closing the sessions still open on it (the app's pool included).</summary>
    /// <returns>A task that completes when the database is gone.</returns>
    public async ValueTask DisposeAsync()
    {
        await using (var pooled = new SqlConnection(ConnectionString))
            SqlConnection.ClearPool(pooled);
        await DropAsync(_serverConnectionString, Name, CancellationToken.None).ConfigureAwait(false);
    }

    internal static string CreateName(string testClassName)
    {
        var simpleName = testClassName[(testClassName.LastIndexOf('.', StringComparison.Ordinal) + 1)..];
        var sanitized = new StringBuilder(simpleName.Length);
        foreach (var character in simpleName)
            sanitized.Append(char.IsAsciiLetterOrDigit(character) || character == '_' ? character : '_');

        var room = MaxNameLength - NamePrefix.Length - 1 - SuffixLength;
        var classPart = sanitized.Length > room ? sanitized.ToString(0, room) : sanitized.ToString();
        return $"{NamePrefix}{classPart}_{Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SuffixLength / 2))}";
    }

    internal static async Task<TestDatabase> CreateAsync(
        string serverConnectionString,
        string name,
        Func<string, CancellationToken, Task>? migrate,
        CancellationToken cancellationToken)
    {
        await using (var connection = await OpenMasterAsync(serverConnectionString, cancellationToken).ConfigureAwait(
            false))
        await using (var command = new SqlCommand(CreateSql, connection))
        {
            command.Parameters.AddWithValue("@name", name);
            await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
        }

        var database = new TestDatabase(serverConnectionString, name);
        if (migrate is null)
            return database;

        try
        {
            await migrate(database.ConnectionString, cancellationToken).ConfigureAwait(false);
            return database;
        }
        catch
        {
            await database.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    /// <summary>
    /// Best effort: drops databases with the prefix created at least <paramref name="olderThan"/> ago; never throws.
    /// </summary>
    internal static async Task DropStaleAsync(
        string serverConnectionString,
        string prefix,
        TimeSpan olderThan,
        CancellationToken cancellationToken)
    {
        try
        {
            foreach (var name in await FindStaleAsync(
                serverConnectionString,
                prefix,
                olderThan,
                cancellationToken).ConfigureAwait(false))
            {
                try
                {
                    await DropAsync(serverConnectionString, name, cancellationToken).ConfigureAwait(false);
                }
                catch (SqlException)
                {
                    // Another run may drop it at the same time, or it is in use: the next run tries again.
                }
            }
        }
        catch (SqlException)
        {
            // Cleanup must not fail the run; creating the test database reports an unreachable server.
        }
    }

    private static async Task<List<string>> FindStaleAsync(
        string serverConnectionString, string prefix, TimeSpan olderThan, CancellationToken cancellationToken)
    {
        await using var connection = await OpenMasterAsync(serverConnectionString, cancellationToken).ConfigureAwait(
            false);
        await using var command = new SqlCommand(StaleSql, connection);
        command.Parameters.AddWithValue("@pattern", EscapeLike(prefix) + "%");
        command.Parameters.AddWithValue("@seconds", (int)olderThan.TotalSeconds);
        await using var reader = await command.ExecuteReaderAsync(cancellationToken).ConfigureAwait(false);
        var names = new List<string>();
        while (await reader.ReadAsync(cancellationToken).ConfigureAwait(false))
            names.Add(reader.GetString(0));
        return names;
    }

    private static async Task DropAsync(string serverConnectionString, string name, CancellationToken cancellationToken)
    {
        await using var connection = await OpenMasterAsync(serverConnectionString, cancellationToken).ConfigureAwait(
            false);
        await using var command = new SqlCommand(DropSql, connection);
        command.Parameters.AddWithValue("@name", name);
        await command.ExecuteNonQueryAsync(cancellationToken).ConfigureAwait(false);
    }

    private static async Task<SqlConnection> OpenMasterAsync(
        string serverConnectionString,
        CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(MasterOf(serverConnectionString));
        try
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            return connection;
        }
        catch
        {
            await connection.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static string MasterOf(string serverConnectionString) =>
        new SqlConnectionStringBuilder(serverConnectionString) { InitialCatalog = "master" }.ConnectionString;

    private static string EscapeLike(string value) =>
        value.Replace(@"\", @"\\", StringComparison.Ordinal).Replace("%", @"\%", StringComparison.Ordinal)
             .Replace("_", @"\_", StringComparison.Ordinal).Replace("[", @"\[", StringComparison.Ordinal);
}
