using Moderato.Modules.AuthorizationServer.Migrations;

namespace Moderato.Migrations;

/// <summary>Adds the authorization server's migrations to the app's Migrator.</summary>
public static class AuthorizationServerMigratorBuilderExtensions
{
    /// <summary>The connection string the step reads, else <c>Default</c>.</summary>
    public const string ConnectionStringName = "AuthorizationServer";

    /// <summary>Adds <see cref="AuthorizationServerMigrations"/> as a step.</summary>
    public static MigratorBuilder AddAuthorizationServer(
        this MigratorBuilder migrator,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(connectionStringName, AuthorizationServerMigrations.MigrateUp);
    }
}
