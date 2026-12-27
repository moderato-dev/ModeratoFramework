namespace Moderato.AspNetCore.Identity;

/// <summary>Mails the code of <see cref="KnownEmailLinking.CodeByMail"/>; <c>AddLoginLinks()</c> of the identity module
/// registers it. Asked in the tenant of the scope.</summary>
public interface ILoginCodeMail
{
    /// <summary>Queues the mail to the address of the user.</summary>
    /// <param name="user">The user who has the address.</param>
    /// <param name="code">The code; it is never logged.</param>
    /// <param name="ct">The cancellation token.</param>
    Task SendAsync(AppUserId user, string code, CancellationToken ct);
}
