using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Moderato.AspNetCore.Bff;

namespace Moderato.AspNetCore.Identity;

/// <summary>What happens when a new login has the email address of an existing user of the tenant. Every way needs an
/// address that the identity provider reports as verified and that is verified for the user too; otherwise the login is
/// refused. <see cref="CodeByMail"/> and <see cref="OldSignIn"/> can be combined: then the person does both.</summary>
[Flags]
[SuppressMessage("Design", "CA1008", Justification = "Zero is no choice, and the app must choose.")]
public enum KnownEmailLinking
{
    /// <summary>No link and no second user: the page says what to do.</summary>
    Refuse = 1,

    /// <summary>Linked at once. Who controls the address at this identity provider gets the account: only for a
    /// provider whose addresses the app trusts.</summary>
    Automatic = 2,

    /// <summary>After a code that the app mails to the address.</summary>
    CodeByMail = 4,

    /// <summary>After a sign-in with a login the user already has.</summary>
    OldSignIn = 8,
}

// Not for the store in memory (tests): it knows no addresses.
[SuppressMessage("Performance", "CA1812", Justification = "Created by dependency injection.")]
internal sealed class KnownEmailValidator(
    IOptions<BffOptions> bff,
    IServiceProviderIsService services
) : IValidateOptions<ModeratoIdentityOptions>
{
    private const KnownEmailLinking Proofs = KnownEmailLinking.CodeByMail | KnownEmailLinking.OldSignIn;

    public ValidateOptionsResult Validate(string? name, ModeratoIdentityOptions options)
    {
        var failures = new List<string>();
        if (bff.Value.HasOpenIdConnect && !options.KnownEmail.ContainsKey(BffDefaults.OpenIdConnectScheme))
        {
            failures.Add(
                "Choose what happens when a new login has the email address of an existing user: AddModeratoIdentity("
                + "identity => identity.WhenEmailIsKnown(BffDefaults.OpenIdConnectScheme, KnownEmailLinking.Refuse)), "
                + "or Automatic, CodeByMail, OldSignIn.");
        }

        foreach (var (scheme, linking) in options.KnownEmail)
        {
            if (linking is not (KnownEmailLinking.Refuse or KnownEmailLinking.Automatic)
                && ((linking & Proofs) == 0 || (linking & ~Proofs) != 0))
            {
                failures.Add(
                    $"{IdentityDefaults.SectionName}:KnownEmail:{scheme} is Refuse, Automatic, CodeByMail, OldSignIn, "
                    + "or CodeByMail and OldSignIn together.");
            }
            else if (linking != KnownEmailLinking.Refuse && !services.IsService(typeof(ILoginCodeMail)))
            {
                failures.Add(
                    $"{IdentityDefaults.SectionName}:KnownEmail:{scheme} links logins, and the person gets a mail "
                    + "about it: add AddIdentityModule(identity => identity.AddLoginLinks()).");
            }
        }

        return failures.Count == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }
}
