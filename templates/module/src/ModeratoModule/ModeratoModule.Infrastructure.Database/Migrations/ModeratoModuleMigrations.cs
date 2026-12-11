using FluentMigrator.Runner;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.Extensions.DependencyInjection;

namespace ModeratoModule.Infrastructure.Database.Migrations;

/// <summary>
/// Runs the module's migrations: from the host's <c>migrate</c> command in the deploy pipeline and from the integration
/// tests' fixture, never at app start (ADR-0005). A container of its own, so each module keeps its own version table.
/// </summary>
public static class ModeratoModuleMigrations
{
    /// <summary>Applies the module's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    public static void MigrateUp(string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        using var services = new ServiceCollection()
            .AddFluentMigratorCore()
            .ConfigureRunner(runner => runner
                .AddSqlServer()
                .WithGlobalConnectionString(connectionString)
                .ScanIn(typeof(ModeratoModuleMigrations).Assembly).For.Migrations())   // FluentMigrator finds migrations by attribute
            .AddScoped<IVersionTableMetaData>(_ => new ModeratoModuleVersionTable())
            .BuildServiceProvider(validateScopes: false);
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp();
    }
}
