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
using Moderato.Modules.Identity.Infrastructure.Database;

namespace Moderato.Modules.Identity.AccountMail;

/// <summary>Adds more than one login per user to the identity module (ADR-0062).</summary>
public static class LoginLinksExtensions
{
    /// <summary>Users add and remove logins, administrators remove them, every added login gives a mail; needs the
    /// mail module (<c>UsedBy("identity")</c>) and a provider.</summary>
    /// <param name="identity">The settings of the identity module.</param>
    /// <param name="configure">Whether users can be merged.</param>
    /// <returns>The same builder.</returns>
    public static IdentityModuleBuilder AddLoginLinks(
        this IdentityModuleBuilder identity,
        Action<LoginLinkOptions>? configure = null)
    {
        ArgumentNullException.ThrowIfNull(identity);
        var options = new LoginLinkOptions();
        configure?.Invoke(options);
        return identity.AddFeature(new LoginLinksFeature(options));
    }

    private sealed class LoginLinksFeature(
        LoginLinkOptions options
    ) : IdentityModuleFeature
    {
        internal override bool CanChangeLogins => true;

        internal override bool CanMerge => options.IsMergingAllowed;

        public override void Install(IServiceCollection services, IConfiguration configuration)
        {
            services.AddModeratoMailTemplates();
            services.AddMailTemplate<LoginCodeMail>();
            services.AddMailTemplate<LoginAddedMail>();
            services.AddScoped(provider => ActivatorUtilities.CreateInstance<LoginMails>(
                provider,
                provider.GetRequiredKeyedService<IMail>(IdentityModule.ModuleName)));
            services.AddScoped<ILoginNotice>(provider => provider.GetRequiredService<LoginMails>());
            services.AddScoped<ILoginCodeMail>(provider => provider.GetRequiredService<LoginMails>());
            services.AddScoped<LoginStore>();
            services.AddScoped<ILoginStore>(provider => provider.GetRequiredService<LoginStore>());
            services.AddScoped<ManageLogins>();
            if (options.IsMergingAllowed)
                services.AddScoped<IAppUserMerger>(provider => provider.GetRequiredService<LoginStore>());

            services.Configure<ModeratoLocalizationOptions>(
                localization => localization.AddFrameworkResources(typeof(LoginLinksExtensions).Assembly));
        }

        public override void UseMessaging(ModuleMessagingBuilder messaging) => messaging.UseMail<IdentityModule>();

        public override void MapEndpoints(IEndpointRouteBuilder app)
        {
            if (app.ServiceProvider.GetService<AccountPage>() is not null)
                LoginLinkEndpoints.MapAccount(app);

            if (app.ServiceProvider.GetService<UserAdministration>() is null)
                return;

            LoginLinkEndpoints.MapAdministration(app);
            if (options.IsMergingAllowed)
                LoginLinkEndpoints.MapMerge(app);
        }
    }
}
