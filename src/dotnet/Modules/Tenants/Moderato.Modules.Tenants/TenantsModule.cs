using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Moderato.AspNetCore.Endpoints;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Outbox;
using Moderato.Localization;
using Moderato.Messaging;
using Moderato.Modularity;
using Moderato.Modules.Tenants.Api;
using Moderato.Modules.Tenants.Application;
using Moderato.Modules.Tenants.Contracts;
using Moderato.Modules.Tenants.Domain;
using Moderato.Modules.Tenants.Infrastructure;
using Moderato.Modules.Tenants.Infrastructure.Database;
using Moderato.MultiTenancy;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.AspNetCore;

namespace Moderato.Modules.Tenants;

/// <summary>The tenant module (ADR-0064): tenants in the database, created, renamed and suspended while the app runs.
/// Added by the host with
/// <see cref="TenantsModuleHostApplicationBuilderExtensions.AddTenantsModule"/>.</summary>
public sealed class TenantsModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>The module name: schema, messaging, audit, route group (<c>/api/moderato/tenants</c>).</summary>
    public const string ModuleName = TenantsTables.Schema;

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;TenantsModule&gt;()</c> instead of
    /// <c>AddTenantsModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(TenantsModuleBuilder))?.ImplementationInstance as TenantsModuleBuilder
            ?? throw new InvalidOperationException(
                "The tenant module needs its settings: add it with builder.AddTenantsModule(tenants => ...).");

        services.AddModeratoMultiTenancy();
        services.AddDbContext<TenantsDbContext>(settings.Database!);
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(provider => new DatabaseTenantCatalog(
            provider.GetRequiredService<IServiceScopeFactory>(),
            provider.GetRequiredService<TimeProvider>()));
        services.Replace(ServiceDescriptor.Singleton<ITenantCatalog>(
            provider => provider.GetRequiredService<DatabaseTenantCatalog>()));
        services.AddSingleton(settings.OldSlugs!);
        services.AddScoped<ITenantStore, TenantStore>();
        services.AddScoped<ITenantScopes, TenantScopes>();
        services.AddScoped<ITenantCreator, TenantCreator>();
        services.AddScoped<CreateTenantWithAdmin>();
        services.AddScoped<GetTenant>();
        services.AddScoped<RenameTenant>();
        services.AddScoped<OwnTenantProfile>();
        services.AddScoped<ChangeTenantStatus>();
        services.AddScoped<ReleaseSlug>();
        services.AddScoped<ManageTenantUsers>();
        services.AddModeratoLocalization(
            localization => localization.AddFrameworkResources(typeof(TenantsModule).Assembly));
        services.AddAuditPolicy(ModuleName, AuditLevel.Full);
        services.AddMessaging(ModuleName, m => m
            .UseEntityFrameworkOutbox<TenantsDbContext>()
            .UseEntityFrameworkAuditing<TenantsDbContext>(audit => audit
                .Entity<Tenant>("tenant", tenant => tenant.Id)
                .Entity<SlugClaim>("tenant-slug", claim => claim.Slug)));
        services.AddPermissions(TenantsPermissions.All);
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        var platform = app.MapGroup("").RequirePlatformUser();
        platform
            .Map<SearchTenantsEndpoint>()
            .Map<GetTenantEndpoint>()
            .Map<CreateTenantEndpoint>()
            .Map<RenameTenantEndpoint>()
            .Map<SuspendTenantEndpoint>()
            .Map<ResumeTenantEndpoint>()
            .Map<ReleaseSlugEndpoint>()
            .Map<SearchTenantUsersEndpoint>()
            .Map<DisableTenantUserEndpoint>()
            .Map<EnableTenantUserEndpoint>();
        // The admins of a tenant keep the profile of their own tenant: in tenant scope, never another one.
        app.MapGroup("")
           .Map<GetOwnTenantProfileEndpoint>()
           .Map<ChangeOwnTenantProfileEndpoint>();
    }
}
