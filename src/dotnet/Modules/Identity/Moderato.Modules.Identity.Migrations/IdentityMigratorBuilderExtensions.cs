using Moderato.Modules.Identity.Migrations;

namespace Moderato.Migrations;

public static class IdentityMigratorBuilderExtensions
{
    public const string ConnectionStringName = "Identity";

    /// <summary>Adds the identity module's migrations.</summary>
    /// <param name="migrator">The app's Migrator.</param>
    /// <param name="hasUsersPerTenant">The same choice as the host's: <see langword="true"/> with
    /// <c>UseUsersPerTenant()</c>, <see langword="false"/> in an app without tenants.</param>
    /// <param name="connectionStringName">The identity database; missing: <c>Default</c>.</param>
    public static MigratorBuilder AddIdentity(
        this MigratorBuilder migrator,
        bool hasUsersPerTenant,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        return migrator.Add(
            connectionStringName,
            (connectionString, loggerFactory) => IdentityMigrations.MigrateUp(
                connectionString,
                hasUsersPerTenant,
                loggerFactory));
    }

    /// <summary>For an app with local accounts: adds one administrator from the secret configuration
    /// (<c>Moderato:Identity:FirstAdmin:Email</c> and <c>:Password</c>), only while no account has
    /// <paramref name="role"/>; it changes no account that exists. The person chooses an own password at the first
    /// sign-in. Call it after <see cref="AddIdentity"/>, with the same database and user scope.</summary>
    public static MigratorBuilder AddFirstAdmin(
        this MigratorBuilder migrator,
        string role,
        bool hasUsersPerTenant,
        string connectionStringName = ConnectionStringName)
    {
        ArgumentNullException.ThrowIfNull(migrator);
        ArgumentException.ThrowIfNullOrWhiteSpace(role);
        return migrator.Add(
            connectionStringName,
            (connectionString, loggerFactory, ct) => FirstAdmin.SeedAsync(
                connectionString,
                role,
                hasUsersPerTenant,
                migrator.Configuration,
                loggerFactory,
                ct));
    }
}
