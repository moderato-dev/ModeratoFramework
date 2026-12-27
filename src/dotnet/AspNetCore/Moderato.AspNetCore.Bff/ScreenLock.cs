using Microsoft.AspNetCore.Authentication;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Moderato.AspNetCore.Bff;

// Signing in uncovers a locked screen. The return address says that a sign-in is for that: it goes along through every
// step and provider.
internal static class ScreenLock
{
    // The ticket store reads and removes it.
    public const string UnlockItem = ".moderato.bff.unlock";

    public static bool IsUnlock(string target) =>
        target.StartsWith(BffDefaults.UnlockedPath, StringComparison.Ordinal)
        && (target.Length == BffDefaults.UnlockedPath.Length || target[BffDefaults.UnlockedPath.Length] == '&');

    // The provider asks for the credentials again: the user may still be signed in there.
    public static AuthenticationProperties Mark(AuthenticationProperties state, string target)
    {
        if (!IsUnlock(target))
            return state;

        state.Items[UnlockItem] = "1";
        state.SetParameter(OpenIdConnectParameterNames.Prompt, OpenIdConnectPrompt.Login);
        return state;
    }
}
