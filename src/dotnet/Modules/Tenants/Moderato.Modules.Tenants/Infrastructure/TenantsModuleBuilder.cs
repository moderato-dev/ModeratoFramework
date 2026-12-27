using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Modules.Tenants.Domain;

namespace Moderato.Modules.Tenants.Infrastructure;

/// <summary>The host's settings of the tenant module: its database, who creates tenants and what happens to a slug
/// after a rename. No defaults: the host does not start until it chose.</summary>
public sealed class TenantsModuleBuilder
{
    private bool _isCreatorChosen;

    internal TenantsModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    internal OldSlugPolicy? OldSlugs { get; private set; }

    /// <summary>Only platform administrators create tenants (permission <c>tenants.create</c>); the app's own code can
    /// always create one through <c>ITenantCreator</c>.</summary>
    public TenantsModuleBuilder CreatedByPlatformAdmins()
    {
        _isCreatorChosen = true;
        return this;
    }

    /// <summary>After a rename the old slug keeps redirecting; it is free only when an administrator releases
    /// it.</summary>
    public TenantsModuleBuilder ReserveOldSlugs() => With(OldSlugPolicy.Reserved);

    /// <summary>After a rename the old slug redirects for <paramref name="period"/>; then another tenant can take
    /// it.</summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="period"/> is not positive.</exception>
    public TenantsModuleBuilder FreeOldSlugsAfter(TimeSpan period)
    {
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(period, TimeSpan.Zero);
        return With(OldSlugPolicy.FreeAfterPeriod(period));
    }

    /// <summary>After a rename the old slug is free at once and does not redirect.</summary>
    public TenantsModuleBuilder FreeOldSlugsAtOnce() => With(OldSlugPolicy.Open);

    /// <summary>The module's database: SQL Server (schema <c>tenants</c>).</summary>
    /// <param name="connectionString">The connection string; often the application's database.</param>
    /// <param name="sqlServer">SQL Server options.</param>
    public TenantsModuleBuilder UseSqlServer(
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Database = (_, options) => options.UseSqlServer(connectionString, sqlServer);
        return this;
    }

    /// <summary>The module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read when the
    /// first <c>DbContext</c> is built: the host's registration needs no secrets.</summary>
    public TenantsModuleBuilder UseSqlServerConnectionString(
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
                    ? $"The tenant module's connection string '{name}' is missing."
                    : $"The tenant module's connection string '{name}' (or '{fallbackName}') is missing.");
            options.UseSqlServer(connectionString, sqlServer);
        };
        return this;
    }

    internal void Validate()
    {
        string[] missing =
        [
            .. Database is null
                ? ["its database: UseSqlServer(...) or UseSqlServerConnectionString(...)"]
                : (string[])[],
            .. _isCreatorChosen ? (string[])[] : ["who creates tenants: CreatedByPlatformAdmins()"],
            .. OldSlugs is null
                ? ["the old slug after a rename: ReserveOldSlugs(), FreeOldSlugsAfter(period) or FreeOldSlugsAtOnce()"]
                : (string[])[],
        ];
        if (missing.Length > 0)
        {
            throw new InvalidOperationException(
                $"AddTenantsModule(tenants => ...) has to choose {string.Join("; ", missing)}.");
        }
    }

    private TenantsModuleBuilder With(OldSlugPolicy policy)
    {
        OldSlugs = policy;
        return this;
    }
}
