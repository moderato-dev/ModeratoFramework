using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.Mail.Migrations;

/// <summary>Runs the mail module's migrations, with its own history <c>mail.VersionInfo</c>.</summary>
public static class MailMigrations
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "mail";

    /// <summary>Applies the pending migrations.</summary>
    /// <param name="connectionString">The mail database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(MailMigrations).Assembly,
            loggerFactory);
}
