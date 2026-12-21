using Moderato.Testing.Architecture;

namespace Ticketing.ConventionTests;

public sealed class KeepingMigrationsOutOfTheHost
{
    [Fact]
    public void The_host_loads_neither_FluentMigrator_nor_a_migrations_assembly() =>
        HostConventions.HostLoadsNoMigrations(typeof(Program).Assembly);
}
