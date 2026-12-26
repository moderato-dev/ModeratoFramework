namespace Moderato.Mail;

/// <summary>Encrypts a waiting mail: every mail is stored encrypted, recipient included, also a failed one. The
/// implementation of the host is based on ASP.NET Core Data Protection (<c>Moderato.Mail.Messaging</c>).</summary>
public interface IMailVault
{
    /// <summary>Encrypts <paramref name="plain"/>.</summary>
    /// <param name="plain">The mail as JSON.</param>
    /// <returns>The encrypted text.</returns>
    string Protect(string plain);

    /// <summary>Decrypts a text of <see cref="Protect"/>.</summary>
    /// <param name="protectedText">The encrypted text.</param>
    /// <returns>The mail as JSON.</returns>
    /// <exception cref="InvalidOperationException">It cannot be read: keys missing or damaged.</exception>
    string Unprotect(string protectedText);
}
