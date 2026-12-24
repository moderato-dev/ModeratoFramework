using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing.Abstractions;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Identity.Contracts;

namespace Moderato.Modules.Identity;

/// <summary>The host's settings of the identity module: its database and, with tenants, the user scope.</summary>
public sealed class IdentityModuleBuilder
{
    internal IdentityModuleBuilder()
    {
    }

    internal Action<IServiceProvider, DbContextOptionsBuilder>? Database { get; private set; }

    internal bool HasUsersPerTenant { get; private set; }

    internal ManagedRolesBuilder? Roles { get; private set; }

    /// <summary>Every tenant has its own app users: one person in two tenants is two users, each with an own profile
    /// and roles; user names and logins are unique within a tenant (ADR-0062). A sign-in without a tenant is a user of
    /// the platform. An app with tenants must choose; one without tenants has nothing to choose.</summary>
    /// <returns>The same builder.</returns>
    public IdentityModuleBuilder UseUsersPerTenant()
    {
        HasUsersPerTenant = true;
        return this;
    }

    /// <summary>Administrators manage the roles in the app (ADR-0061): who has which role, which static roles are on
    /// and which every new user gets; endpoints under <c>/api/moderato/identity</c>. Every static role then needs its
    /// levels: <c>AddRole(role, RoleLevels.Tenant, permissions)</c>. Not together with roles from claims.</summary>
    public IdentityModuleBuilder ManageRoles(Action<ManagedRolesBuilder>? configure = null)
    {
        Roles ??= new ManagedRolesBuilder();
        configure?.Invoke(Roles);
        return this;
    }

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
    /// <summary>Stores the app users of every sign-in scheme in ASP.NET Core Identity
    /// (<see cref="IdentityModuleUser"/>, schema <c>identity</c>): call it before <c>AddModeratoIdentity</c>, which
    /// then uses it as its app user store. The host also adds messaging (<c>AddModeratoMessaging</c>) for the app user
    /// and security events. Identity's options stay ASP.NET Core's.</summary>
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

        var services = builder.Services;
        services.AddOptions<IdentityModuleOptions>()
            .Configure(options => options.HasUsersPerTenant = settings.HasUsersPerTenant)
            .ValidateOnStart();
        services.TryAddEnumerable(
            ServiceDescriptor.Singleton<IValidateOptions<IdentityModuleOptions>, IdentityModuleOptionsValidator>());
        services.AddDataProtection();   // the token providers' protector
        services.Configure<IdentityOptions>(
            identity => identity.Stores.SchemaVersion = IdentitySchemaVersions.Version1);
        var identity = services.AddIdentityCore<IdentityModuleUser>()
            .AddSignInManager<IdentityModuleSignInManager>()
            .AddDefaultTokenProviders();
        if (settings.HasUsersPerTenant)
        {
            services.AddDbContext<IdentityModuleDbContext, PerTenantIdentityModuleDbContext>(database);
            services.AddModuleMessaging<PerTenantIdentityModuleDbContext>(hasManagedRoles: settings.Roles is not null);
            identity.AddEntityFrameworkStores<PerTenantIdentityModuleDbContext>();
        }
        else
        {
            services.AddDbContext<IdentityModuleDbContext>(database);
            services.AddModuleMessaging<IdentityModuleDbContext>(hasManagedRoles: settings.Roles is not null);
            identity.AddEntityFrameworkStores<IdentityModuleDbContext>();
        }

        services.TryAddScoped<IAppUserStore, IdentityAppUserStore>();
        services.TryAddScoped<ISecurityEventRecorder, SecurityEventRecorder>();
        services.Configure<ModeratoLocalizationOptions>(
            localization => localization.AddFrameworkResources(typeof(IdentityModuleBuilder).Assembly));
        if (settings.Roles is not null)
        {
            services.AddSingleton(settings);
            builder.AddModule<IdentityModule>();
        }

        return builder;
    }

    private static void AddModuleMessaging<TDbContext>(this IServiceCollection services, bool hasManagedRoles)
        where TDbContext : IdentityModuleDbContext
    {
        services.AddMessaging(IdentityModuleTables.Schema, messaging => messaging
            .Publishes<AppUserCreatedIntegrationEvent>()
            .Publishes<LoginAddedIntegrationEvent>()
            .Publishes<LoginRemovedIntegrationEvent>()
            .Publishes<AppUserRolesChangedIntegrationEvent>()
            .UseEntityFrameworkOutbox<TDbContext>()
            .UseEntityFrameworkAuditing<TDbContext>(audit =>
            {
                if (hasManagedRoles)
                    IdentityModule.Audit(audit);
            }));
        services.ConfigureDbContext<TDbContext>(
            (provider, options) => options.AddInterceptors(new AppUserEventsInterceptor(provider)));
    }
}
