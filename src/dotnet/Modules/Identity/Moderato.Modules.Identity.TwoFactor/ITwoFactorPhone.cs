using Moderato.Modules.Identity.Infrastructure;

namespace Moderato.Modules.Identity.TwoFactor;

/// <summary>Reset by phone: the app sends the code with its own provider, as a text message or a call. Only asked for
/// a user with a confirmed phone number (<c>PhoneNumberConfirmed</c>).</summary>
public interface ITwoFactorPhone
{
    /// <summary>Sends the code to <c>user.PhoneNumber</c>; the user types it on the sign-in page.</summary>
    /// <param name="user">The user who lost the second step.</param>
    /// <param name="code">Eight digits, valid for 10 minutes.</param>
    /// <param name="cancellationToken">The cancellation token.</param>
    Task SendAsync(IdentityModuleUser user, string code, CancellationToken cancellationToken);
}
