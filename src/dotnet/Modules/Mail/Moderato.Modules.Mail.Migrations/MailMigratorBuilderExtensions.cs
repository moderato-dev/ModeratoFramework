using Moderato.Modules.Mail.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the mail module to the app's Migrator.</summary>
public static class MailMigratorBuilderExtensions
{
    /// <summary>The default connection string name.</summary>
    public const string ConnectionStringName = "Mail";

    /// <summary>Migrates the mail module in the database of <paramref name="connectionStringName"/>.</summary>
    /// <param name="migrator">The Migrator.</param>
    /// <param name="connectionStringName">The connection string name.</param>
    public static MigratorBuilder AddMail(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, MailMigrations.MigrateUp);
    }
}
