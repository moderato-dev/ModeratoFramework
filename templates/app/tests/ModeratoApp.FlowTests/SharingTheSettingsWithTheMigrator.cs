using ModeratoApp.Host;
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests;

/// <summary>
/// The Migrator runs with the host's environment (one set of connection strings), so it reads the
/// same names: a renamed setting on one side would migrate one database and run on another.
/// </summary>
public sealed class SharingTheSettingsWithTheMigrator
{
    [Fact]
    public void The_Migrator_reads_the_connection_string_names_of_the_host() =>
        Assert.Equal(
            (HostSettings.DefaultConnectionStringName, HostSettings.AuditConnectionStringName, HostSettings.IdentityConnectionStringName, HostSettings.JobsConnectionStringName),
            (DatabaseMigrations.DefaultConnectionStringName, DatabaseMigrations.AuditConnectionStringName, DatabaseMigrations.IdentityConnectionStringName, DatabaseMigrations.JobsConnectionStringName));
}
