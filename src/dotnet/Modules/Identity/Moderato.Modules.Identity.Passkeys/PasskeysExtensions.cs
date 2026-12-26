using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moderato.AspNetCore.Bff;
using Moderato.Localization;
using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.Passkeys;

/// <summary>Adds passkeys to the identity module.</summary>
public static class PasskeysExtensions
{
    /// <summary>Users with a local account can add passkeys; the device always verifies the user. With subdomains per
    /// tenant: set <c>IdentityPasskeyOptions.ServerDomain</c> before the first passkey.</summary>
    /// <param name="identity">The settings of the identity module.</param>
    /// <param name="use">How a passkey counts: there is no default.</param>
    /// <returns>The same builder.</returns>
    public static IdentityModuleBuilder AddPasskeys(this IdentityModuleBuilder identity, PasskeyUse use)
    {
        ArgumentNullException.ThrowIfNull(identity);
        if (!Enum.IsDefined(use))
        {
            throw new ArgumentOutOfRangeException(
                nameof(use),
                use,
                "Choose how a passkey counts: PasskeyUse.SignIn (without a password) or PasskeyUse.SecondStep.");
        }

        return identity.AddFeature(new PasskeysFeature(use));
    }

    private sealed class PasskeysFeature(
        PasskeyUse use
    ) : IdentityModuleFeature
    {
        private const string Required = "required";
        private const string Preferred = "preferred";

        public override void Install(IServiceCollection services, IConfiguration configuration)
        {
            if (use == PasskeyUse.SecondStep && !HasSecondStepIn(services))
            {
                throw new InvalidOperationException(
                    "PasskeyUse.SecondStep needs the second step and its ways back: call identity.AddTwoFactor(...) "
                    + "of Moderato.Modules.Identity.TwoFactor too, or choose PasskeyUse.SignIn.");
            }

            services.AddSingleton(new PasskeySettings(use));
            services.AddSingleton<PasskeyAdditions>();
            services.AddScoped<PasskeyAccounts>();
            services.AddScoped<IPasskeyAccounts>(provider => provider.GetRequiredService<PasskeyAccounts>());
            services.AddScoped<ManageOwnPasskeys>();
            if (use == PasskeyUse.SignIn)
                services.AddScoped<IPasskeySignIn, PasskeySignIn>();

            // After the settings of the app: verifying the user is not up to it.
            services.PostConfigure<IdentityPasskeyOptions>(options =>
            {
                options.UserVerificationRequirement = Required;
                options.ResidentKeyRequirement = use == PasskeyUse.SignIn ? Required : Preferred;
            });
            services.Configure<ModeratoLocalizationOptions>(
                localization => localization.AddFrameworkResources(typeof(PasskeysExtensions).Assembly));
        }

        public override void MapEndpoints(IEndpointRouteBuilder app) => PasskeyEndpoints.Map(app);

        private static bool HasSecondStepIn(IServiceCollection services) =>
            services.Select(service => service.ImplementationInstance)
                .OfType<IdentityModuleBuilder>()
                .Any(settings => settings.Features.Exists(feature => feature.HasSecondStep));
    }
}

internal sealed record PasskeySettings(PasskeyUse Use);
