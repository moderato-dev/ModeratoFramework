using ModeratoApp.Host;
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests;

/// <summary>
/// The Migrator runs with the host's environment (one set of connection strings and <c>Host:JobsAdapter</c>), so it reads the
/// same names: a renamed setting on one side would migrate one database and run on another.
/// </summary>
public sealed class SharingTheSettingsWithTheMigrator
{
    [Fact]
    public void The_Migrator_reads_the_connection_string_names_and_the_jobs_adapter_of_the_host() =>
        Assert.Equal(
            (HostSettings.DefaultConnectionStringName, HostSettings.AuditConnectionStringName, HostSettings.IdentityConnectionStringName, HostSettings.JobsConnectionStringName, HostSettings.JobsAdapter),
            (DatabaseMigrations.DefaultConnectionStringName, DatabaseMigrations.AuditConnectionStringName, DatabaseMigrations.IdentityConnectionStringName, DatabaseMigrations.JobsConnectionStringName, DatabaseMigrations.JobsAdapter));
}
