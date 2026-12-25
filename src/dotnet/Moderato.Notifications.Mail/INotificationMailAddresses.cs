using Moderato.Mail.Abstractions;

namespace Moderato.Notifications.Mail;

/// <summary>Finds the mail address of a user; the app connects its user data.</summary>
public interface INotificationMailAddresses
{
    /// <summary>Reads the recipient.</summary>
    /// <param name="userId">The user.</param>
    /// <param name="tenantId">The tenant of the notification.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The recipient, or <see langword="null"/> when the user has no address (no mail is sent).</returns>
    Task<MailRecipient?> FindAsync(string userId, Guid? tenantId, CancellationToken cancellationToken);
}
