namespace Moderato.AspNetCore.Bff;

/// <summary>
/// A local account that can hold a one-time password (<c>AddModeratoBffLocalSignIn&lt;TUser&gt;</c>): the sign-in asks
/// for an own password before there is a session, then clears the flag. The identity module's user has it.
/// </summary>
public interface IOneTimePasswordAccount
{
    /// <summary>The password is a one-time password: the next sign-in asks for an own one.</summary>
    bool HasOneTimePassword { get; set; }
}
