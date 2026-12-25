using Moderato.Migrations;
using ModeratoApp.Host;
using ModeratoApp.Migrator;

namespace ModeratoApp.FlowTests;

// One set of connection strings for the host and the Migrator: a renamed one would migrate one database and run on
// another.
public sealed class SharingTheSettingsWithTheMigrator
{
    [Fact]
    public void The_Migrator_migrates_the_databases_the_host_reads()
    {
        var migrator = new MigratorBuilder();

        DatabaseMigrations.Configure(migrator);

        var names = migrator.Steps.Select(step => step.ConnectionStringName).ToHashSet(StringComparer.Ordinal);
        Assert.Contains(HostSettings.AuditConnectionStringName, names);
#if (signIn)
        Assert.Contains(HostSettings.DefaultConnectionStringName, names);
#endif
#if (authLocal || appUsers)
        Assert.Contains(HostSettings.IdentityConnectionStringName, names);
#endif
#if (aiClients)
        Assert.Contains(HostSettings.AuthorizationServerConnectionStringName, names);
#endif
#if (tenantDb)
        Assert.Contains(HostSettings.TenantsConnectionStringName, names);
#endif
#if (hangfire)
        Assert.Contains(HostSettings.JobsConnectionStringName, names);
#endif
    }
}
