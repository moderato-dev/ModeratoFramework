using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Moderato.Modules.Identity;

/// <summary>The host's settings of the identity module: its database.</summary>
public sealed class IdentityModuleBuilder
{
    internal IdentityModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    /// <summary>The identity module's database: SQL Server (schema <c>identity</c>).</summary>
    /// <param name="connectionString">The connection string; often the application's database (one schema per
    /// module).</param>
    /// <param name="sqlServer">SQL Server options, e.g. <c>sql => sql.EnableRetryOnFailure()</c>.</param>
    /// <returns>The same builder.</returns>
    public IdentityModuleBuilder UseSqlServer(
        string connectionString,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);
        Database = (_, options) => options.UseSqlServer(connectionString, sqlServer);
        return this;
    }

    /// <summary>
    /// The identity module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read when the
    /// first <c>DbContext</c> is built: the host's registration needs no secrets (build-time OpenAPI generation,
    /// tools).
    /// </summary>
    /// <param name="name">The connection string name, e.g. <c>Identity</c>.</param>
    /// <param name="sqlServer">SQL Server options.</param>
    /// <param name="fallbackName">The connection string name to use when <paramref name="name"/> has no setting, e.g.
    /// <c>Default</c> (one database for the whole app).</param>
    /// <returns>The same builder.</returns>
    public IdentityModuleBuilder UseSqlServerConnectionString(
        string name,
        Action<SqlServerDbContextOptionsBuilder>? sqlServer = null,
        string? fallbackName = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        Database = (provider, options) => options.UseSqlServer(
            ConnectionString(provider.GetRequiredService<IConfiguration>(), name, fallbackName)
                ?? throw new InvalidOperationException(fallbackName is null
                    ? $"The identity module's connection string '{name}' is missing."
                    : $"The identity module's connection string '{name}' (or '{fallbackName}') is missing."),
            sqlServer);
        return this;
    }

    private static string? ConnectionString(IConfiguration configuration, string name, string? fallbackName) =>
        configuration.GetConnectionString(name) ?? (fallbackName is null
            ? null
            : configuration.GetConnectionString(fallbackName));
}

/// <summary>Adds the identity module to a host.</summary>
public static class IdentityModuleHostApplicationBuilderExtensions
{
    /// <summary>
    /// Adds ASP.NET Core Identity for <see cref="IdentityUser"/> accounts (<c>AddIdentityCore</c> +
    /// <c>AddSignInManager</c> + <c>AddDefaultTokenProviders</c> for password reset and confirmation tokens) on the
    /// module's EF Core store in schema <c>identity</c>. Identity's options stay ASP.NET Core's
    /// (<c>services.Configure&lt;IdentityOptions&gt;</c>: password rules, lockout); the store schema is version 1 (no
    /// passkeys yet). The BFF signs in with it through <c>AddModeratoBffLocalSignIn&lt;IdentityUser&gt;()</c>; the
    /// Migrator runs <c>IdentityMigrations.MigrateUp</c>.
    /// </summary>
    /// <param name="builder">The host builder.</param>
    /// <param name="configure">The settings, e.g. <c>identity =>
    /// identity.UseSqlServerConnectionString("Identity")</c>.</param>
    /// <returns>The same builder.</returns>
    /// <exception cref="InvalidOperationException">No database.</exception>
    public static IHostApplicationBuilder AddIdentityModule(
        this IHostApplicationBuilder builder,
        Action<IdentityModuleBuilder> configure)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configure);

        var settings = new IdentityModuleBuilder();
        configure(settings);
        var database = settings.Database
            ?? throw new InvalidOperationException(
                "The identity module needs a database: identity => identity.UseSqlServer(...) or "
                + "UseSqlServerConnectionString(...).");

        builder.Services.AddDbContext<IdentityModuleDbContext>(database);
        builder.Services.AddDataProtection();   // the token providers' protector
        builder.Services.Configure<IdentityOptions>(
            identity => identity.Stores.SchemaVersion = IdentitySchemaVersions.Version1);
        builder.Services.AddIdentityCore<IdentityUser>()
            .AddSignInManager()
            .AddDefaultTokenProviders()
            .AddEntityFrameworkStores<IdentityModuleDbContext>();
        return builder;
    }
}
