using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Settings.Infrastructure;

/// <summary>The host's settings of the settings module: its database and how fast other instances follow.</summary>
public sealed class SettingsModuleBuilder
{
    internal SettingsModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    internal TimeSpan RefreshInterval { get; private set; } = TimeSpan.FromSeconds(5);

    /// <summary>How often each instance asks the database whether another instance changed a value; default 5 seconds.
    /// The instance that makes a change uses it at once.</summary>
    public SettingsModuleBuilder RefreshEvery(TimeSpan interval)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        RefreshInterval = interval;
        return this;
    }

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
