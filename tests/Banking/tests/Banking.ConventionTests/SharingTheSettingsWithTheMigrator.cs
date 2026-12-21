using Banking.Domain.Shared;
using Banking.Host;
using Banking.Migrator;
using Moderato.Migrations;

namespace Banking.ConventionTests;

// One set of connection strings for the host and the Migrator: a renamed one would migrate one database and run on
// another.
public sealed class SharingTheSettingsWithTheMigrator
{
    [Fact]
    public void The_Migrator_migrates_the_databases_the_host_reads()
    {
        var migrator = new MigratorBuilder();

        DatabaseMigrations.Configure(migrator);

        Assert.Equal(
            [
                BankingNames.ConnectionStringName,
                HostSettings.AuditConnectionStringName,
                HostSettings.JobsConnectionStringName
            ],
            migrator.Steps.Select(step => step.ConnectionStringName));
    }
}
