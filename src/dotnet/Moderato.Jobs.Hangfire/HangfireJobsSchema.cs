using Hangfire.SqlServer;
using Microsoft.Data.SqlClient;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// Hangfire's SQL Server schema, for the deploy pipeline: Hangfire's tables are infrastructure in their own schema,
/// versioned by Hangfire, not a module migration. Install (or upgrade) it before the host starts, with an identity that
/// may run DDL; the host itself only checks the version unless
/// <see cref="HangfireJobsOptions.IsSchemaInstalledAtStart"/>.
/// </summary>
public static class HangfireJobsSchema
{
    /// <summary>The Hangfire schema version this adapter needs (Hangfire.SqlServer 1.8: 9).</summary>
    public static int RequiredVersion => SqlServerObjectsInstaller.LatestSchemaVersion;

    /// <summary>
    /// Installs or upgrades Hangfire's tables in <paramref name="schemaName"/>; does nothing when up to date.
    /// </summary>
    /// <param name="connectionString">The database, with rights to create the schema and its tables.</param>
    /// <param name="schemaName">The schema; <see cref="HangfireJobsOptions.SchemaName"/>.</param>
    /// <param name="cancellationToken">Cancels opening the connection.</param>
    /// <returns>A task that completes when the schema is up to date.</returns>
    public static async Task InstallAsync(
        string connectionString,
        string schemaName = "hangfire",
        CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);
        var connection = new SqlConnection(connectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            SqlServerObjectsInstaller.Install(connection, schemaName, enableHeavyMigrations: true);
        }
    }

    /// <summary>
    /// The install script, for pipelines that run SQL files (idempotent; upgrades older Hangfire schemas).
    /// </summary>
    /// <param name="schemaName">The schema; <see cref="HangfireJobsOptions.SchemaName"/>.</param>
    /// <returns>The T-SQL script.</returns>
    public static string GetInstallScript(string schemaName = "hangfire")
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(schemaName);
        return SqlServerObjectsInstaller.GetInstallScript(schemaName, enableHeavyMigrations: true);
    }
}
