using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing;
using Moderato.Auditing.Primitives;
using Moderato.EntityFrameworkCore.Auditing;
using Moderato.Modularity;
using Moderato.Modules.Identity.Api;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity;

/// <summary>The management of users and roles (ADR-0061) and the own account (ADR-0062): endpoints under
/// <c>/api/moderato/identity</c> and audit records. Only in an app that calls
/// <see cref="IdentityModuleBuilder.ManageRoles"/> or <see cref="IdentityModuleBuilder.AddAccountPage"/>; added by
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

        services.TryAddSingleton(TimeProvider.System);
        AddAuditing(services);
        if (settings.Roles is { } roles)
            AddManagedRoles(services, roles, settings.HasUsersPerTenant);

        if (settings.AccountPage is { } page)
            AddAccountPage(services, page.Build());
    }

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (app.ServiceProvider.GetService<ManagedRoles>() is { } roles)
            MapManagedRoles(app, roles.HasOwnRoles);

        if (app.ServiceProvider.GetService<AccountPage>() is { } page)
            MapAccountPage(app, page);
    }

    internal static void Audit(AuditedEntitiesBuilder audit) => audit
        .Entity<Role>("role", role => role.Key, role => role.Field(nameof(Role.PermissionList), "permissions"))
        .Entity<AppUserRoleRow>("role-assignment", row => row.UserId)
        .Entity<IdentityModuleUser>("user", user => user.Id)
        .Entity<UserProfile>("user-profile", profile => profile.UserId)
        .Entity<NamedTenantAdmin>("named-tenant-admin", named => named.Id);

    private static void AddManagedRoles(
        IServiceCollection services,
        ManagedRolesBuilder roles,
        bool hasUsersPerTenant)
    {
        // A role that was taken away stops at the next request (ADR-0061); the app's configuration still wins.
        services.Configure<ModeratoIdentityOptions>(identity => identity.RoleRefresh = RoleRefreshMode.EveryRequest);
        services.AddSingleton<IValidateOptions<IdentityModuleOptions>, ManagedRolesValidator>();
        services.AddSingleton(roles.Settings);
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
        if (hasUsersPerTenant)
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
        services.AddPermissions(IdentityPermissions.All);
    }

    private static void AddAccountPage(IServiceCollection services, AccountPage page)
    {
        services.AddSingleton(page);
        services.AddScoped<OwnAccountStore>();
        services.AddScoped<IOwnAccountStore>(provider => provider.GetRequiredService<OwnAccountStore>());
        services.AddScoped<IUserProfiles>(provider => provider.GetRequiredService<OwnAccountStore>());
        services.AddScoped<IBffUserProfiles>(provider => provider.GetRequiredService<OwnAccountStore>());
        services.AddScoped<IOwnPassword, OwnPassword>();
        services.AddScoped<ReadOwnAccount>();
        services.AddScoped<SaveOwnProfile>();
        services.AddScoped<ChangeOwnPassword>();
        services.TryAddScoped<IUserSessionReadStore, UserSessionReadStore>();
        services.AddScoped<ManageOwnSessions>();
        if (page.HasAvatars)
            services.AddScoped<ManageOwnAvatar>();
    }

    private static void AddAuditing(IServiceCollection services) =>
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
                .Ignore("lastSignInAt")
                .Ignore("isNameFromProvider")
                .Ignore("isEmailFromProvider"))
            .Entity("user-profile", AuditLevel.Full, profile => profile
                .ExcludeValue("language")
                .ExcludeValue("timeZone")
                .ExcludeValue("fieldValues"))
            .Entity("named-tenant-admin", AuditLevel.Full, named => named.ExcludeValue("email")));

    private static void MapAccountPage(IEndpointRouteBuilder app, AccountPage page)
    {
        app.Map<GetOwnAccountEndpoint>()
            .Map<SaveOwnProfileEndpoint>()
            .Map<ChangeOwnPasswordEndpoint>()
            .Map<ListOwnSessionsEndpoint>()
            .Map<EndOwnSessionsEndpoint>()
            .Map<EndOwnSessionEndpoint>();
        if (page.HasAvatars)
            app.Map<OwnAvatarEndpoints>();
    }

    private static void MapManagedRoles(IEndpointRouteBuilder app, bool hasOwnRoles)
    {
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

        if (!hasOwnRoles)
            return;

        app.Map<CreateRoleEndpoint>()
            .Map<CopyRoleEndpoint>()
            .Map<EditRoleEndpoint>()
            .Map<DeleteRoleEndpoint>();
    }
}
