using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Localization;
using Moderato.Mail;
using Moderato.Mail.Messaging;
using Moderato.Mail.Templates;
using Moderato.Messaging;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>Adds forgot password and email change to the identity module.</summary>
public static class AccountMailsExtensions
{
    private const string ForgotPasswordPath = "/account/forgot-password";

    /// <summary>Forgot password and email change by a mailed link; needs the mail module (<c>UsedBy("identity")</c>)
    /// and a provider.</summary>
    /// <param name="identity">The settings of the identity module.</param>
    /// <param name="configure">The pages the links open.</param>
    /// <returns>The same builder.</returns>
    public static IdentityModuleBuilder AddAccountMails(
        this IdentityModuleBuilder identity,
        Action<AccountMailOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        return identity.AddFeature(new AccountMailsFeature(configure));
    }

    private sealed class AccountMailsFeature(
        Action<AccountMailOptions>? configure
    ) : IdentityModuleFeature
    {
        internal override bool CanChangeEmail => true;

        internal override bool CanResetPasswordByMail => true;

        public override void Install(IServiceCollection services, IConfiguration configuration)
        {
            services.AddOptions<AccountMailOptions>().Configure(options => configure?.Invoke(options));
            services.Configure<BffOptions>(bff => bff.ForgotPasswordPath ??= ForgotPasswordPath);
            // The links live as long as the mails (1 hour), not for the ASP.NET Core default of 1 day.
            services.Configure<AccountMailTokenOptions>(_ => { });
            services.Configure<IdentityOptions>(identity =>
            {
                identity.Tokens.PasswordResetTokenProvider = AccountMailTokenProvider.ProviderName;
                identity.Tokens.ChangeEmailTokenProvider = AccountMailTokenProvider.ProviderName;
                identity.Tokens.ProviderMap[AccountMailTokenProvider.ProviderName] = new TokenProviderDescriptor(
                    typeof(AccountMailTokenProvider));
            });
            services.AddTransient<AccountMailTokenProvider>();
            // These mails are Markdown: the default renderer cannot write them.
            services.AddModeratoMailTemplates();
            services.AddMailTemplate<ResetPasswordMail>();
            services.AddMailTemplate<ConfirmNewEmailMail>();
            services.AddScoped(provider => ActivatorUtilities.CreateInstance<AccountMails>(
                provider,
                provider.GetRequiredKeyedService<Moderato.Mail.Abstractions.IMail>(IdentityModule.ModuleName)));
            services.Configure<ModeratoLocalizationOptions>(
                localization => localization.AddFrameworkResources(typeof(AccountMailsExtensions).Assembly));
        }

        public override void UseMessaging(ModuleMessagingBuilder messaging) => messaging.UseMail<IdentityModule>();

        public override void MapEndpoints(IEndpointRouteBuilder app) => AccountMailEndpoints.Map(app);
    }
}
