namespace Moderato.Modules.Identity.Infrastructure;

/// <summary>Where <see cref="IdentityModuleBuilder.RefuseBreachedPasswords"/> looks a new password up: one of the two
/// or both.</summary>
public sealed class BreachedPasswordsBuilder
{
    internal BreachedPasswordsBuilder()
    {
    }

    internal bool HasCommonPasswords { get; private set; }

    internal bool HasHaveIBeenPwned { get; private set; }

    /// <summary>A list of the most used passwords, inside the app: no connection.</summary>
    /// <returns>The same builder.</returns>
    public BreachedPasswordsBuilder UseCommonPasswords()
    {
        HasCommonPasswords = true;
        return this;
    }

    /// <summary>Have I Been Pwned, online (<c>https://api.pwnedpasswords.com</c>). Only the first 5 characters of the
    /// SHA-1 hash of the password leave the server. When it does not answer the password is accepted, with a warning in
    /// the log.</summary>
    /// <returns>The same builder.</returns>
    public BreachedPasswordsBuilder UseHaveIBeenPwned()
    {
        HasHaveIBeenPwned = true;
        return this;
    }
}
