using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;
using Moderato.AspNetCore.Endpoints;
using Moderato.AspNetCore.Identity;
using Moderato.Auditing;
using Moderato.Auditing.EntityFrameworkCore;
using Moderato.Auditing.Primitives;
using Moderato.Localization;
using Moderato.Modularity;
using Moderato.Modules.Identity.Api;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Contracts;
using Moderato.Modules.Identity.Domain;
using Moderato.Modules.Identity.Infrastructure;
using Moderato.Modules.Identity.Infrastructure.Database;
using Moderato.MultiTenancy.AspNetCore;
using Moderato.StronglyTypedValues;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity;

/// <summary>The management of users and roles (ADR-0061) and the own account (ADR-0062): endpoints under
/// <c>/api/moderato/identity</c> and audit records. Only in an app that calls
/// <see cref="IdentityModuleBuilder.ManageRoles"/>, <see cref="IdentityModuleBuilder.ManageUsers"/> or
/// <see cref="IdentityModuleBuilder.AddAccountPage"/>; added by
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
                + "identity.ManageRoles(...)), ManageUsers() or AddAccountPage().");

        if (settings.Roles is not null)
        {
            // A role that was taken away stops at the next request (ADR-0061); the app's configuration still wins.
            services.Configure<ModeratoIdentityOptions>(
                identity => identity.RoleRefresh = RoleRefreshMode.EveryRequest);
            services.AddSingleton<IValidateOptions<IdentityModuleOptions>, ManagedRolesValidator>();
            services.AddScoped<IRoleProvider>(provider => provider.GetRequiredService<StoredRoles>());
            services.Replace(ServiceDescriptor.Scoped<IUnitAccess, RolesUnitAccess>());
        }

        services.TryAddSingleton(TimeProvider.System);
        services.AddStronglyTypedValues(IdentityStronglyTypedValues.Catalog);
        if (settings.HasAdministration)
            services.AddSingleton(new UserAdministration(CanManageRoles: settings.Roles is not null)
            {
                CanInvite = settings.Features.Any(feature => feature.CanInvite),
                CanResetTwoFactor = settings.Features.Any(feature => feature.CanResetTwoFactor),
                CanRemoveLogins = settings.Features.Any(feature => feature.CanChangeLogins),
                CanMerge = settings.Features.Any(feature => feature.CanMerge),
            });

        services.AddSingleton(settings.Roles?.Settings ?? new ManagedRoles());
        services.AddSingleton(provider => new StoredRolesCache(provider.GetRequiredService<TimeProvider>()));
        services.AddScoped<StoredRoles>();
        services.AddScoped<IAccessResolver, AccessResolver>();
        services.AddScoped<IAuthorizationHandler, PermissionOnUnitHandler>();
        services.AddSingleton<IAuthorizationHandler, PermissionOnTenantHandler>();
        services.AddScoped<IAuthorizationHandler, PermissionOnAnyLevelHandler>();
        services.AddScoped<RoleInheritance>();
        services.AddScoped<IUnitMemberReadStore, UnitMemberReadStore>();
        services.AddScoped<ReadUnitMembers>();
        services.AddScoped<IRoleStore, RoleStore>();
        services.AddScoped<IRoleAssignmentStore, RoleAssignmentStore>();
        if (settings is { HasUsersPerTenant: true, Roles: not null })
        {
            services.AddScoped<INamedAdminStore, NamedAdminStore>();
            services.AddScoped<TenantAdmins>();
            services.AddScoped<ITenantAdmins>(provider => provider.GetRequiredService<TenantAdmins>());
            services.AddScoped<IFirstTenantAdmin>(provider => provider.GetRequiredService<TenantAdmins>());
        }

        services.AddScoped<RoleCatalog>();
        services.AddScoped<ManageSignInRequirements>();
        services.AddScoped<UserReach>();
        services.AddScoped<UserGuard>();
        services.AddScoped<ReadUsers>();
        services.AddScoped<ReadUser>();
        services.AddScoped<ReadUserPermissions>();
        services.AddScoped<RoleChoices>();
        services.AddScoped<IOneTimePasswords, OneTimePasswords>();
        services.AddScoped<OwnPasswordCheck>();
        services.AddScoped<EditUser>();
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
                .Ignore("lastSignInAt")
                .Ignore("rolesSyncedAt")
                .Ignore("isNameFromProvider")
                .Ignore("isEmailFromProvider"))
            .Entity("user-profile", AuditLevel.Full, profile => profile
                .ExcludeValue("language")
                .ExcludeValue("timeZone")
                .ExcludeValue("fieldValues"))
            .Entity("invitation", AuditLevel.Full, invitation => invitation
                .ExcludeValue("email")
                .Ignore("tokenHash"))
            .Entity("named-tenant-admin", AuditLevel.Full, named => named.ExcludeValue("email")));
        services.AddPermissions(IdentityPermissions.All);
        if (settings.AccountPage is { } page)
        {
            AddAccountPage(
                services,
                page.Build() with
                {
                    CanChangeEmail = settings.Features.Any(feature => feature.CanChangeEmail),
                    CanChangeLogins = settings.Features.Any(feature => feature.CanChangeLogins),
                });
        }


        foreach (var feature in settings.Features)
        {
            services.AddSingleton(feature);
            feature.Install(services, configuration);
        }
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

    /// <inheritdoc />
    public void MapEndpoints(IEndpointRouteBuilder app)
    {
        ArgumentNullException.ThrowIfNull(app);
        // Outside a tenant: the accounts and roles that belong to none.
        app = app.MapGroup("").AllowPlatformUser();
        if (app.ServiceProvider.GetService<AccountPage>() is { } page)
            MapAccountPage(app, page);

        foreach (var feature in app.ServiceProvider.GetServices<IdentityModuleFeature>())
            feature.MapEndpoints(app);

        if (app.ServiceProvider.GetService<UserAdministration>() is null)
            return;

        if (app.ServiceProvider.GetService<SignInRequirements>() is { CanTenantsRequireMore: true })
            app.Map<SignInRequirementEndpoints>();
        app.Map<SearchUsersEndpoint>()
            .Map<GetUserAccessEndpoint>()
            .Map<GetUserEndpoint>()
            .Map<EditUserEndpoint>()
            .Map<SetOneTimePasswordEndpoint>()
            .Map<GetUserPermissionsEndpoint>()
            .Map<GetUserRolesEndpoint>()
            .Map<DisableUsersEndpoint>()
            .Map<EnableUsersEndpoint>()
            .Map<DisableUserEndpoint>()
            .Map<EnableUserEndpoint>()
            .Map<ListUserSessionsEndpoint>()
            .Map<EndUserSessionsEndpoint>()
            .Map<EndUserSessionEndpoint>();
        if (!app.ServiceProvider.GetRequiredService<UserAdministration>().CanManageRoles)
            return;

        app.Map<ListRolesEndpoint>()
            .Map<GetRoleEndpoint>()
            .Map<ListPermissionsEndpoint>()
            .Map<DisableRoleEndpoint>()
            .Map<EnableRoleEndpoint>()
            .Map<PreviewDefaultRoleEndpoint>()
            .Map<MakeRoleDefaultEndpoint>()
            .Map<MakeRoleNotDefaultEndpoint>()
            .Map<AssignRoleEndpoint>()
            .Map<RemoveRoleEndpoint>();
        if (app.ServiceProvider.GetRequiredService<IServiceProviderIsService>().IsService(typeof(IUnitTree)))
        {
            app.Map<ListUnitMembersEndpoint>()
                .Map<ListAssignableUnitsEndpoint>();
        }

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
        .Entity<UserProfile>("user-profile", profile => profile.UserId)
        .Entity<NamedTenantAdmin>("named-tenant-admin", named => named.Id)
        .Entity<Invitation>(
            "invitation",
            invitation => invitation.Id,
            invitation => invitation.Field(nameof(Invitation.RoleList), "roles"));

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
}
