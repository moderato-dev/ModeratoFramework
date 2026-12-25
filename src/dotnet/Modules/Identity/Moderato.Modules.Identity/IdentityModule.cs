using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.Localization;
using Moderato.Modularity;
using Moderato.Modules.Identity.Api;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity;

/// <summary>The management of users and roles (ADR-0061): endpoints under <c>/api/moderato/identity</c> and audit
/// records. Only in an app that calls <see cref="IdentityModuleBuilder.ManageRoles"/>; added by
/// <see cref="IdentityModuleHostApplicationBuilderExtensions.AddIdentityModule"/>.</summary>
public sealed class IdentityModule : IFrameworkModule, IModuleWithEndpoints
{
    /// <summary>The module name: schema, messaging, audit, route group.</summary>
    public const string ModuleName = IdentityModuleTables.Schema;

    /// <inheritdoc />
    public string Name => ModuleName;

    /// <inheritdoc />
    /// <exception cref="InvalidOperationException">Added with <c>AddModule&lt;IdentityModule&gt;()</c> instead of
    /// <c>AddIdentityModule(...)</c>.</exception>
    public void Install(IServiceCollection services, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(services);
        var settings = services.LastOrDefault(
            d => d.ServiceType == typeof(IdentityModuleBuilder))?.ImplementationInstance as IdentityModuleBuilder
            ?? throw new InvalidOperationException(
                "The identity module needs its settings: add it with builder.AddIdentityModule(identity => "
                + "identity.ManageRoles(...)).");

        // A role that was taken away stops at the next request (ADR-0061); the app's configuration still wins.
        services.Configure<ModeratoIdentityOptions>(identity => identity.RoleRefresh = RoleRefreshMode.EveryRequest);
        services.AddSingleton<IValidateOptions<IdentityModuleOptions>, ManagedRolesValidator>();
        services.TryAddSingleton(TimeProvider.System);
        services.AddSingleton(settings.Roles!.Settings);
        services.AddSingleton(provider => new StoredRolesCache(provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<StoredRoles>();
        services.AddScoped<IRoleProvider>(provider => provider.GetRequiredService<StoredRoles>());
        services.AddScoped<IAccessResolver, AccessResolver>();
        services.Replace(ServiceDescriptor.Scoped<IUnitAccess, RolesUnitAccess>());
        services.AddScoped<IAuthorizationHandler, PermissionOnUnitHandler>();
        services.AddScoped<IAuthorizationHandler, PermissionOnAnyLevelHandler>();
        services.AddScoped<RoleInheritance>();
        services.AddScoped<IUnitMemberReadStore, UnitMemberReadStore>();
        services.AddScoped<ReadUnitMembers>();
        services.AddScoped<IRoleStore, RoleStore>();
        services.AddScoped<IRoleAssignmentStore, RoleAssignmentStore>();
        if (settings.HasUsersPerTenant)
        {
            services.AddScoped<INamedAdminStore, NamedAdminStore>();
            services.AddScoped<TenantAdmins>();
            services.AddScoped<ITenantAdmins>(provider => provider.GetRequiredService<TenantAdmins>());
            services.AddScoped<IFirstTenantAdmin>(provider => provider.GetRequiredService<TenantAdmins>());
        }

        services.AddScoped<RoleCatalog>();
        services.AddScoped<UserReach>();
        services.AddScoped<ReadUsers>();
        services.AddScoped<ManageUsers>();
        services.AddScoped<IUserSessionReadStore, UserSessionReadStore>();
        services.AddScoped<ManageUserSessions>();
        services.AddScoped<ReadRoles>();
        services.AddScoped<ChangeOwnRole>();
        services.AddScoped<SwitchRole>();
        services.AddScoped<AssignRole>();
        services.AddModeratoLocalization(
            localization => localization.AddFrameworkResources(typeof(IdentityModule).Assembly));
        services.AddAuditPolicy(ModuleName, AuditLevel.Full, audit => audit
            .Entity("user", AuditLevel.Full, user => user
                .ExcludeValue("displayName")
                .ExcludeValue("userName")
                .ExcludeValue("email")
                .ExcludeValue("phoneNumber")
                .ExcludeValue("passwordHash")
                .Ignore("normalizedUserName")
                .Ignore("normalizedEmail")
                .Ignore("securityStamp")
                .Ignore("sessionStamp")
                .Ignore("concurrencyStamp")
                .Ignore("accessFailedCount")
                .Ignore("lastSignInAt"))
            .Entity("named-tenant-admin", AuditLevel.Full, named => named.ExcludeValue("email")));
        services.AddPermissions(IdentityPermissions.All);
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        app.Map<ListRolesEndpoint>()
            .Map<GetRoleEndpoint>()
            .Map<ListPermissionsEndpoint>()
            .Map<DisableRoleEndpoint>()
            .Map<EnableRoleEndpoint>()
            .Map<PreviewDefaultRoleEndpoint>()
            .Map<MakeRoleDefaultEndpoint>()
            .Map<MakeRoleNotDefaultEndpoint>()
            .Map<GetUserRolesEndpoint>()
            .Map<AssignRoleEndpoint>()
            .Map<RemoveRoleEndpoint>()
            .Map<SearchUsersEndpoint>()
            .Map<GetUserAccessEndpoint>()
            .Map<DisableUsersEndpoint>()
            .Map<EnableUsersEndpoint>()
            .Map<DisableUserEndpoint>()
            .Map<EnableUserEndpoint>()
            .Map<ListUserSessionsEndpoint>()
            .Map<EndUserSessionsEndpoint>()
            .Map<EndUserSessionEndpoint>();
        if (app.ServiceProvider.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IUnitTree)))
            app.Map<ListUnitMembersEndpoint>();

        if (!app.ServiceProvider.GetRequiredService<ManagedRoles>().HasOwnRoles)
            return;

        app.Map<CreateRoleEndpoint>()
            .Map<CopyRoleEndpoint>()
            .Map<EditRoleEndpoint>()
            .Map<DeleteRoleEndpoint>();
    }

    internal static void Audit(AuditedEntitiesBuilder audit) => audit
        .Entity<Role>("role", role => role.Key, role => role.Field(nameof(Role.PermissionList), "permissions"))
        .Entity<AppUserRoleRow>("role-assignment", row => row.UserId)
        .Entity<IdentityModuleUser>("user", user => user.Id)
        .Entity<NamedTenantAdmin>("named-tenant-admin", named => named.Id);
}
