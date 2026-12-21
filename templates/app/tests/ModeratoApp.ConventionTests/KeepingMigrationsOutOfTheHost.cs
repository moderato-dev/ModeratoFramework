using Moderato.Testing.Architecture;

namespace ModeratoApp.ConventionTests;

/// <summary>
/// ModeratoApp.Migrator runs the migrations before the host starts; the host never loads them (ADR-0005).
/// </summary>
public sealed class KeepingMigrationsOutOfTheHost
{
    [Fact]
    public void The_host_loads_neither_FluentMigrator_nor_a_migrations_assembly() =>
        HostConventions.HostLoadsNoMigrations(typeof(Program).Assembly);
}
