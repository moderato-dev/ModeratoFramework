using System.Security.Claims;
using Microsoft.Extensions.Options;

namespace Moderato.AspNetCore.Identity;

// User: whose address it is, when the login can be linked.
internal sealed record KnownEmail(KnownEmailLinking Linking, AppUserId? User, string Email);

// A login that no user has yet, with the address of a user of the tenant.
[System.Diagnostics.CodeAnalysis.SuppressMessage(
    "Performance",
    "CA1812",
    Justification = "Created by dependency injection.")]
internal sealed class KnownEmails(
    IAppUserStore store,
    IOptionsMonitor<ModeratoIdentityOptions> options
)
{
    // Null: nobody has the address.
    public async Task<KnownEmail?> FindAsync(string scheme, ClaimsPrincipal signIn, CancellationToken ct)
    {
        var profile = ProviderProfile.Of(signIn);
        if (profile.Email is not { } email)
            return null;

        var users = await store.FindByEmailAsync(email, ct);
        if (users.Count == 0)
            return null;

        // Verified on both sides: somebody could have put this address on an own user, waiting for its owner.
        return profile.IsEmailVerified
            && users is [{ IsVerified: true, User: { IsEnabled: true } user }]
            && options.CurrentValue.KnownEmail.TryGetValue(scheme, out var linking)
            && linking != KnownEmailLinking.Refuse
                ? new KnownEmail(linking, user.Id, email)
                : new KnownEmail(KnownEmailLinking.Refuse, User: null, email);
    }
}
