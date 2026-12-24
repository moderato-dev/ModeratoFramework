using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Settings.Infrastructure;

/// <summary>The host's settings of the settings module: its database and secret store.</summary>
public sealed class SettingsModuleBuilder
{
    internal SettingsModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>The settings module's database: SQL Server (schema <c>settings</c>).</summary>
    /// <param name="connectionString">The connection string; often the application's database (one schema per
    /// module).</param>
    /// <param name="sqlServer">SQL Server options, e.g. <c>sql => sql.EnableRetryOnFailure()</c>.</param>
    public SettingsModuleBuilder UseSqlServer(
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Database = (_, options) => options.UseSqlServer(connectionString, sqlServer);
        return this;
    }

    /// <summary>The settings module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read
    /// when the first <c>DbContext</c> is built: the host's registration needs no secrets (build-time OpenAPI
    /// generation, tools).</summary>
    public SettingsModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) => options.UseSqlServer(
            ConnectionString(provider.GetRequiredService<IConfiguration>(), name, fallbackName)
                ?? throw new InvalidOperationException(fallbackName is null
                    ? $"The settings module's connection string '{name}' is missing."
                    : $"The settings module's connection string '{name}' (or '{fallbackName}') is missing."),
            sqlServer);
        return this;
    }

    /// <summary>Keeps the values of secret settings in the module's database, encrypted with ASP.NET Core Data
    /// Protection: for a host without a vault. The host does not start unless its key ring is stored outside a database
    /// and encrypted itself: <c>AddDataProtection().SetApplicationName(…).PersistKeysTo…(…)
    /// .ProtectKeysWithCertificate(…)</c>.</summary>
    public SettingsModuleBuilder UseDatabaseSecretStore()
    {
        IsDatabaseSecretStore = true;
        return this;
    }

    internal bool IsDatabaseSecretStore { get; private set; }

    internal void Validate()
    {
        if (Database is null)
        {
            throw new InvalidOperationException(
                "The settings module has no database: add settings.UseSqlServer(connectionString) or "
                + "settings.UseSqlServerConnectionString(name).");
        }
    }

    private static string? ConnectionString(IConfiguration configuration, string name, string? fallbackName) =>
        configuration.GetConnectionString(name) ?? (fallbackName is null
            ? null
            : configuration.GetConnectionString(fallbackName));
}
