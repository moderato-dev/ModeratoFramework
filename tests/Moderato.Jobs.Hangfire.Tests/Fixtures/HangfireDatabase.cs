using Moderato.Testing.Integration;

namespace Moderato.Jobs.Hangfire.Tests.Fixtures;

/// <summary>A test class's database with Hangfire's schema, installed the way the deploy pipeline does it.</summary>
public sealed class HangfireDatabase(
    TestSqlServer sqlServer
) : DatabaseFixture(sqlServer)
{
    public string ConnectionString => Database.ConnectionString;

    /// <summary>Deletes every row (jobs, sets, hashes, servers) and keeps the schema and its version.</summary>
    public Task ResetAsync() => Database.ResetAsync(["hangfire.Schema"], TestContext.Current.CancellationToken);

    protected override Task MigrateAsync(string connectionString, CancellationToken cancellationToken) =>
        HangfireJobsSchema.InstallAsync(connectionString, cancellationToken: cancellationToken);
}
