using System.Reflection;
using FluentMigrator.Runner;
using FluentMigrator.Runner.VersionTableInfo;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Migrations;

/// <summary>
/// Runs one module's FluentMigrator migrations (ADR-0005): from the app's Migrator and from the integration tests (which run the
/// Migrator's own code), never at app start. A container of its own per module, so each keeps its own history
/// (<see cref="ModuleVersionTable"/>).
/// </summary>
public static class ModuleMigrations
{
    /// <summary>Applies the pending migrations of <paramref name="migrationsAssembly"/> to the module's schema.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="schema">The module's schema; its history is <c>&lt;schema&gt;.VersionInfo</c>.</param>
    /// <param name="migrationsAssembly">The module's <c>&lt;M&gt;.Database.Migrations</c> assembly: every <c>[Migration]</c> class in it runs.</param>
    /// <exception cref="ArgumentException">The connection string is empty or <paramref name="schema"/> is not a plain identifier.</exception>
    public static void MigrateUp(string connectionString, string schema, Assembly migrationsAssembly)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        SchemaName.ThrowIfNotPlain(schema, nameof(schema));
        ArgumentNullException.ThrowIfNull(migrationsAssembly);

        using var services = new ServiceCollection()
            .AddFluentMigratorCore()
            .ConfigureRunner(runner => runner
                .AddSqlServer()
                .WithGlobalConnectionString(connectionString)
                .ScanIn(migrationsAssembly).For.Migrations())
            .AddScoped<IVersionTableMetaData>(_ => new ModuleVersionTable(schema))
            .BuildServiceProvider(validateScopes: false);
        using var scope = services.CreateScope();
        scope.ServiceProvider.GetRequiredService<IMigrationRunner>().MigrateUp();
    }
}
