using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Hosting;

namespace Moderato.Jobs.Hangfire;

/// <summary>
/// At host start, before the server: installs Hangfire's schema when
/// <see cref="HangfireJobsOptions.IsSchemaInstalledAtStart"/>, otherwise checks that the deploy pipeline installed the
/// required version, so a missing schema fails the start with what to do instead of failing every job.
/// </summary>
internal sealed class HangfireSchemaInitializer(
    HangfireJobsStorage storage,
    HangfireJobsOptions options
) : IHostedService
{
    private const int InvalidObjectName = 208;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (options.IsSchemaInstalledAtStart)
        {
            await HangfireJobsSchema.InstallAsync(
                storage.ConnectionString,
                storage.SchemaName,
                cancellationToken).ConfigureAwait(false);
            return;
        }

        var version = await ReadVersionAsync(cancellationToken).ConfigureAwait(false);
        if (version is null || version < HangfireJobsSchema.RequiredVersion)
        {
            throw new InvalidOperationException(
                $"Hangfire schema '{storage.SchemaName}' is {(version is null
                    ? "missing"
                    : $"at version {version}")}; this host needs version "
                + $"{HangfireJobsSchema.RequiredVersion}. Install it in the deploy pipeline with "
                    + "HangfireJobsSchema.InstallAsync (or its "
                + "GetInstallScript), or set IsSchemaInstalledAtStart for local runs.");
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    [SuppressMessage(
        "Security",
        "CA2100:Review SQL queries for security vulnerabilities",
        Justification = "The schema name comes from the host's options and is quoted as an identifier.")]
    private async Task<int?> ReadVersionAsync(CancellationToken cancellationToken)
    {
        var connection = new SqlConnection(storage.ConnectionString);
        await using (connection.ConfigureAwait(false))
        {
            await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
            var command =
                new SqlCommand(
                    "SELECT TOP (1) [Version] FROM "
                    + $"[{storage.SchemaName.Replace("]", "]]", StringComparison.Ordinal)}].[Schema]",
                    connection);
            await using (command.ConfigureAwait(false))
            {
                try
                {
                    return await command.ExecuteScalarAsync(cancellationToken).ConfigureAwait(false) as int?;
                }
                catch (SqlException exception) when (exception.Number == InvalidObjectName)
                {
                    return null;
                }
            }
        }
    }
}
