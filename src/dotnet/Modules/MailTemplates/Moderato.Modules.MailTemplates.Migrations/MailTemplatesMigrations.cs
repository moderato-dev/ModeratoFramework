using Microsoft.Extensions.Logging;
using Moderato.Migrations;

namespace Moderato.Modules.MailTemplates.Migrations;

/// <summary>Runs the mail template module's migrations, with its own history
/// <c>mailTemplates.VersionInfo</c>.</summary>
public static class MailTemplatesMigrations
{
    /// <summary>The module's schema.</summary>
    public const string Schema = "mailTemplates";

    /// <summary>Applies the pending migrations.</summary>
    /// <param name="connectionString">The module's database, with rights to run DDL.</param>
    /// <param name="loggerFactory">Logs every applied migration; none: silent.</param>
    public static void MigrateUp(string connectionString, ILoggerFactory? loggerFactory = null) =>
        ModuleMigrations.MigrateUp(
            connectionString,
            Schema,
            FrameworkTables.Outbox,
            typeof(MailTemplatesMigrations).Assembly,
            loggerFactory);
}
