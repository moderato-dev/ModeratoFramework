using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Identity;
using Moderato.Messaging;
using Moderato.Modules.Identity.Application;
using Moderato.MultiTenancy.Abstractions;
using Moderato.Units.Abstractions;

namespace Moderato.Modules.Identity.Infrastructure;

internal sealed class IdentityModuleOptions
{
    public bool HasUsersPerTenant { get; set; }

    public TimeSpan SignInHistoryKeptFor { get; set; }
}

// ADR-0062: whose users the tenants see is the app's choice, without a default.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class IdentityModuleOptionsValidator(
    IServiceProviderIsService services
) : IValidateOptions<IdentityModuleOptions>
{
    public ValidateOptionsResult Validate(string? name, IdentityModuleOptions options)
    {
        if (!services.IsService(typeof(IMessagePump)))
        {
            return ValidateOptionsResult.Fail(
                "The identity module publishes app user events, but the host has no messaging to send them: add "
                + "builder.AddModeratoMessaging(messaging => messaging.UseInProcess()) or another transport.");
        }

        var isMultiTenant = services.IsService(typeof(ITenantContext));
        if (isMultiTenant == options.HasUsersPerTenant)
            return ValidateOptionsResult.Success;

        return ValidateOptionsResult.Fail(isMultiTenant
            ? "This app has tenants: choose the user scope of the identity module: AddIdentityModule(identity => "
                + "identity.UseUsersPerTenant()) gives every tenant its own users (the Migrator: "
                + "AddIdentity(hasUsersPerTenant: true))."
            : "The identity module has users per tenant, but the app has no tenants: add AddModeratoMultiTenancy() or "
                + "remove UseUsersPerTenant().");
    }
}

[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class ManagedRolesValidator(
    IServiceProvider services,
    IServiceProviderIsService known,
    ManagedRoles settings
) : IValidateOptions<IdentityModuleOptions>
{
    public ValidateOptionsResult Validate(string? name, IdentityModuleOptions options)
    {
        if (services.GetService<IStaticRoles>() is not { } roles)
        {
            return ValidateOptionsResult.Fail(
                "ManageRoles() needs the app users: add builder.AddModeratoIdentity(...) after AddIdentityModule.");
        }

        var failures = new List<string>();
        if (services.GetRequiredService<IOptions<ModeratoIdentityOptions>>().Value.RoleSource.Kind
            == RoleSourceKind.Claims)
        {
            failures.Add("An app has one role source: the roles come from claims (RoleSource:Kind = Claims, "
                + "UseProviderManagedUsers), so remove ManageRoles().");
        }

        failures.AddRange(roles.All.Where(role => (role.Levels & ~RoleLevels.ThisLevelOnly) == RoleLevels.None).Select(
            role => $"Role '{role.Name}' has no level: AddRole(\"{role.Name}\", RoleLevels.Tenant, ...) says where it "
                + "can be given."));
        failures.AddRange(roles.All.Where(role => Guid.TryParse(role.Name, out _)).Select(
            role => $"Role '{role.Name}' cannot be a GUID: those are the keys of own roles."));
        if (settings.TenantAdminRole is null == options.HasUsersPerTenant)
        {
            failures.Add(options.HasUsersPerTenant
                ? "Every tenant keeps a tenant admin: say which role that is with "
                    + "ManageRoles(roles => roles.UseTenantAdminRole(\"admin\"))."
                : "The app has no tenants: remove UseTenantAdminRole(...).");
        }

        if (settings.TenantAdminRole is { } admin && !roles.All.Any(
            role => role.Name == admin && role.Levels.HasFlag(RoleLevels.Tenant)))
        {
            failures.Add($"The tenant admin role '{admin}' is no static role for a tenant: "
                + $"AddRole(\"{admin}\", RoleLevels.Tenant, ...).");
        }

        if (!known.IsService(typeof(IUnitTree)) && (settings.OwnRoleLevels.HasFlag(RoleLevels.Unit)
            || roles.All.Any(role => role.Levels.HasFlag(RoleLevels.Unit))))
        {
            failures.Add("A role can be given on a unit, but the app does not say where its units are stored: "
                + "services.AddUnitTree<TDbContext>().");
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
