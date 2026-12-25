using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Moderato.Modules.Platform.Infrastructure;

/// <summary>The host's settings of the platform module: its database. No defaults: the host does not start until it
/// chose.</summary>
public sealed class PlatformModuleBuilder
{
    internal PlatformModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>The module's database: SQL Server (schema <c>platform</c>).</summary>
    /// <param name="connectionString">The connection string; often the application's database.</param>
    /// <param name="sqlServer">SQL Server options.</param>
    public PlatformModuleBuilder UseSqlServer(
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Database = (_, options) => options.UseSqlServer(connectionString, sqlServer);
        return this;
    }

    /// <summary>The module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read when the
    /// first <c>DbContext</c> is built.</summary>
    public PlatformModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            var connectionString = configuration.GetConnectionString(name)
                ?? (fallbackName is null ? null : configuration.GetConnectionString(fallbackName))
                ?? throw new InvalidOperationException(fallbackName is null
                    ? $"The platform module's connection string '{name}' is missing."
                    : $"The platform module's connection string '{name}' (or '{fallbackName}') is missing.");
            options.UseSqlServer(connectionString, sqlServer);
        };
        return this;
    }

    internal void Validate()
    {
        if (Database is null)
        {
            throw new InvalidOperationException(
                "AddPlatformModule(platform => ...) has to choose its database: UseSqlServer(...) or "
                + "UseSqlServerConnectionString(...).");
        }
    }
}
