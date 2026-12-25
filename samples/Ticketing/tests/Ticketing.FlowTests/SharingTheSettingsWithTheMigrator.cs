using Catalog.Domain.Shared;
using Moderato.Migrations;
using Payments.Domain.Shared;
using Reservations.Domain.Shared;
using Ticketing.Host;
using Ticketing.Migrator;

namespace Ticketing.FlowTests;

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
                CatalogNames.ConnectionStringName,
                PaymentsNames.ConnectionStringName,
                ReservationsNames.ConnectionStringName,
                HostSettings.AuditConnectionStringName,
                HostSettings.SettingsConnectionStringName,
                HostSettings.TenantsConnectionStringName,
                HostSettings.IdentityConnectionStringName,
                HostSettings.MailConnectionStringName,
                HostSettings.AuthorizationServerConnectionStringName,
                HostSettings.JobsConnectionStringName,
            ],
            migrator.Steps.Select(step => step.ConnectionStringName));
    }
}
