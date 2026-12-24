using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Moderato.Auditing.Abstractions;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Localization;
using Moderato.Messaging;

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

    /// <summary>The identity module's database by connection string name (<c>ConnectionStrings:&lt;name&gt;</c>), read
    /// when the first <c>DbContext</c> is built: the host's registration needs no secrets (build-time OpenAPI
    /// generation, tools).</summary>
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
    /// <summary>Adds ASP.NET Core Identity for <see cref="IdentityUser"/> accounts on the module's EF Core store, and
    /// stores security events for the audit module (list <c>identity</c> in its <c>AuditedModules</c>; the host needs
    /// <c>AddModeratoMessaging</c>). Identity's options stay ASP.NET Core's. Sign in with
    /// <c>AddModeratoBffLocalSignIn&lt;IdentityUser&gt;()</c>.</summary>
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
        builder.Services.AddMessaging(IdentityModuleTables.Schema, messaging => messaging
            .UseEntityFrameworkOutbox<IdentityModuleDbContext>()
            .UseEntityFrameworkAuditing<IdentityModuleDbContext>(_ => { }));
        builder.Services.TryAddScoped<ISecurityEventRecorder, SecurityEventRecorder>();
        builder.Services.Configure<ModeratoLocalizationOptions>(
            localization => localization.AddFrameworkResources(typeof(IdentityModuleBuilder).Assembly));
        return builder;
    }
}
