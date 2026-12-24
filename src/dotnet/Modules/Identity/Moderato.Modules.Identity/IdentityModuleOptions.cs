using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.Messaging;
using Moderato.MultiTenancy.Abstractions;

namespace Moderato.Modules.Identity;

internal sealed class IdentityModuleOptions
{
    public bool HasUsersPerTenant { get; set; }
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
