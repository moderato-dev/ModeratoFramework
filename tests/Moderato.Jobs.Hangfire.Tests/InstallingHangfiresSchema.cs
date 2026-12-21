using System.Diagnostics.CodeAnalysis;
using Microsoft.Data.SqlClient;
using Moderato.Jobs.Hangfire.Tests.Fixtures;
using Moderato.Testing.Integration;

namespace Moderato.Jobs.Hangfire.Tests;

/// <summary>
/// Hangfire's tables live in their own schema and are installed by the deploy pipeline; a host installs them itself
/// only when told to, and otherwise refuses to start without them.
/// </summary>
[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class InstallingHangfiresSchema(
    TestSqlServer sqlServer
)
{
    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Installs_the_schema_the_adapter_needs_from_the_deploy_pipeline()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(
            nameof(InstallingHangfiresSchema),
            cancellationToken: Cancel);

        await HangfireJobsSchema.InstallAsync(database.ConnectionString, "jobs_hf", Cancel);

        Assert.Equal(HangfireJobsSchema.RequiredVersion, await VersionAsync(database.ConnectionString, "jobs_hf"));
    }

    [Fact]
    public async Task Refuses_to_start_a_host_whose_database_lacks_the_schema()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(
            nameof(InstallingHangfiresSchema),
            cancellationToken: Cancel);

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => HangfireContractHost.StartAsync(database.ConnectionString, _ => { }));

        Assert.Contains("Hangfire schema 'hangfire' is missing", exception.Message, StringComparison.Ordinal);
        Assert.Contains("HangfireJobsSchema.InstallAsync", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Installs_the_schema_at_start_when_the_host_is_told_to()
    {
        await using var database = await sqlServer.CreateDatabaseAsync(
            nameof(InstallingHangfiresSchema),
            cancellationToken: Cancel);

        await using (await HangfireContractHost.StartAsync(
            database.ConnectionString,
            _ => { },
            o => o.IsSchemaInstalledAtStart = true))
        {
        }

        Assert.Equal(HangfireJobsSchema.RequiredVersion, await VersionAsync(database.ConnectionString, "hangfire"));
    }

    [SuppressMessage(
        "Security",
        "CA2100",
        Justification = "Test helper: the schema names are constants of these tests.")]
    private static async Task<int> VersionAsync(string connectionString, string schema)
    {
        await using var connection = new SqlConnection(connectionString);
        await connection.OpenAsync(Cancel);
        await using var command = new SqlCommand($"SELECT TOP (1) [Version] FROM [{schema}].[Schema]", connection);
        return (int)(await command.ExecuteScalarAsync(Cancel))!;
    }
}
