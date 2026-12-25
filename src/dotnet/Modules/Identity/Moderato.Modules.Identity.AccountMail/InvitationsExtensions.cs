using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Identity;
using Moderato.Localization;
using Moderato.Mail;
using Moderato.Mail.Abstractions;
using Moderato.Mail.Messaging;
using Moderato.Mail.Templates;
using Moderato.Messaging;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>Adds invitations to the identity module (ADR-0036).</summary>
public static class InvitationsExtensions
{
    /// <summary>Invite people by mail, with the roles they get; needs <c>ManageRoles()</c> or <c>ManageUsers()</c>, the
    /// mail module (<c>UsedBy("identity")</c>) and a provider.</summary>
    /// <param name="identity">The settings of the identity module.</param>
    /// <param name="acceptedBy">Who can accept: there is no default.</param>
    /// <param name="configure">How long a link works.</param>
    /// <returns>The same builder.</returns>
    public static IdentityModuleBuilder AddInvitations(
        this IdentityModuleBuilder identity,
        InvitationAcceptance acceptedBy,
        Action<InvitationOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (!Enum.IsDefined(acceptedBy))
        {
            throw new ArgumentOutOfRangeException(
                nameof(acceptedBy),
                acceptedBy,
                "Choose who can accept an invitation: InvitationAcceptance.OnlyInvitedAddress (recommended) or "
                + "AnyoneWithLink.");
        }

        return identity.AddFeature(new InvitationsFeature(acceptedBy, configure));
    }

    private sealed class InvitationsFeature(
        InvitationAcceptance acceptedBy,
        Action<InvitationOptions>? configure
    ) : IdentityModuleFeature
    {
        internal override bool CanInvite => true;

        public override void Install(IServiceCollection services, IConfiguration configuration)
        {
            if (!services.Any(service => service.ServiceType == typeof(UserAdministration)))
            {
                throw new InvalidOperationException(
                    "Invitations belong to the user administration: call identity.ManageRoles() or ManageUsers() too.");
            }

            services.AddOptions<InvitationOptions>()
                .Configure(options =>
                {
                    configure?.Invoke(options);
                    options.AcceptedBy = acceptedBy;
                })
                .Validate(options => options.LinksExpireAfter > TimeSpan.Zero, "LinksExpireAfter must be positive.")
                .ValidateOnStart();
            services.AddModeratoMailTemplates();
            services.AddMailTemplate<InvitationMail>();
            services.AddScoped<InvitationRoles>();
            services.AddScoped(provider => ActivatorUtilities.CreateInstance<ManageInvitations>(
                provider,
                provider.GetRequiredKeyedService<IMail>(IdentityModule.ModuleName)));
            services.AddScoped<AcceptInvitations>();
            services.AddScoped<IAppUserInvitations, AppUserInvitations>();
            services.Configure<ModeratoLocalizationOptions>(
                localization => localization.AddFrameworkResources(typeof(InvitationsExtensions).Assembly));
        }

        public override void UseMessaging(ModuleMessagingBuilder messaging) => messaging.UseMail<IdentityModule>();

        public override void MapEndpoints(IEndpointRouteBuilder app) => InvitationEndpoints.Map(app);
    }
}
