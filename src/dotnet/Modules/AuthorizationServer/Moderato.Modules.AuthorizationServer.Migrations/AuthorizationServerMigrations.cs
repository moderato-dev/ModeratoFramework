using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.AuthorizationServer.Migrations;

/// <summary>Runs the authorization server's migrations, with its own history <c>oauth.VersionInfo</c>.</summary>
public static class AuthorizationServerMigrations
{
    /// <summary>The module's schema (<c>AuthorizationServerDefaults.Schema</c>).</summary>
    public const string Schema = "oauth";

    /// <summary>Applies the authorization server's pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs the module and every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(AuthorizationServerMigrations).Assembly,
            loggerFactory);
}
