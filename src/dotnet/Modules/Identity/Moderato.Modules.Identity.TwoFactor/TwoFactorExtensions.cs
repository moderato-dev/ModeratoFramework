using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Localization;
using Moderato.Mail;
using Moderato.Mail.Messaging;
using Moderato.Mail.Templates;
using Moderato.Messaging;
using Moderato.Modules.Identity.Application;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.TwoFactor;

/// <summary>Adds the second step at the sign-in to the identity module.</summary>
public static class TwoFactorExtensions
{
    /// <summary>Users with a local account can turn on a second step: a code of an authenticator app.</summary>
    /// <param name="identity">The settings of the identity module.</param>
    /// <param name="appName">The name of the app in the authenticator app.</param>
    /// <param name="waysBack">What a user can do who lost the second step; at least one.</param>
    /// <exception cref="ArgumentException"><paramref name="waysBack"/> chooses nothing.</exception>
    public static IdentityModuleBuilder AddTwoFactor(
        this IdentityModuleBuilder identity,
        string appName,
        Action<TwoFactorWaysBackBuilder> waysBack)
    {
        ArgumentNullException.ThrowIfNull(identity);
        ArgumentException.ThrowIfNullOrWhiteSpace(appName);
        ArgumentNullException.ThrowIfNull(waysBack);
        var chosen = new TwoFactorWaysBackBuilder();
        waysBack(chosen);
        if (!chosen.HasAny)
        {
            throw new ArgumentException(
                "Choose what a user can do who lost the second step: UseRecoveryCodes(), UseAdministratorReset(), "
                + "UseMailReset(), UsePhoneReset<TPhone>() or several.",
                nameof(waysBack));
        }

        return identity.AddFeature(new TwoFactorFeature(new TwoFactorSettings(appName, chosen)));
    }

    private sealed class TwoFactorFeature(
        TwoFactorSettings settings
    ) : IdentityModuleFeature
    {
        internal override bool HasSecondStep => true;

        internal override bool CanResetTwoFactor => settings.WaysBack.HasAdministratorReset;

        public override void Install(IServiceCollection services, IConfiguration configuration)
        {
            if (CanResetTwoFactor && !services.Any(service => service.ServiceType == typeof(UserAdministration)))
            {
                throw new InvalidOperationException(
                    "UseAdministratorReset() belongs to the user administration: call identity.ManageRoles() or "
                    + "ManageUsers() too.");
            }

            services.AddSingleton(settings);
            services.AddSingleton<SecondStepSupport>();
            services.AddSingleton<AuthenticatorKeys>();
            services.AddScoped<SecondSteps>();
            services.AddScoped<ISecondStep>(provider => provider.GetRequiredService<SecondSteps>());
            services.AddScoped<TwoFactorResets>();
            services.AddScoped<ManageOwnTwoFactor>();
            services.AddScoped<ISignInStep, TwoFactorStep>();
            services.AddScoped<ISignInStep, SetUpTwoFactorStep>();
            settings.WaysBack.Phone?.Invoke(services);
            if (CanResetTwoFactor)
                services.AddScoped<ResetTwoFactorOfUser>();

            if (settings.WaysBack.HasMail)
            {
                services.AddModeratoMailTemplates();
                services.AddMailTemplate<TwoFactorResetCodeMail>();
                services.AddMailTemplate<TwoFactorWasResetMail>();
            }

            if (settings.WaysBack.HasMailReset)
                services.AddHostedService<MailboxAloneWarning>();

            services.Configure<ModeratoLocalizationOptions>(
                localization => localization.AddFrameworkResources(typeof(TwoFactorExtensions).Assembly));
        }

        public override void UseMessaging(ModuleMessagingBuilder messaging)
        {
            if (settings.WaysBack.HasMail)
                messaging.UseMail<IdentityModule>();
        }

        public override void MapEndpoints(IEndpointRouteBuilder app) => TwoFactorEndpoints.Map(app, settings.WaysBack);
    }
}

internal sealed record TwoFactorSettings(string AppName, TwoFactorWaysBackBuilder WaysBack);
