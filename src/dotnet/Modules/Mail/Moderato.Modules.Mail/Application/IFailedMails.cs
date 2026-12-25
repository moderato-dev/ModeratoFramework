namespace Moderato.Modules.Mail.Application;

/// <summary>A mail that failed after all attempts. Never the content or the recipient.</summary>
/// <param name="Id">The ID.</param>
/// <param name="Template">The mail type.</param>
/// <param name="FailedAt">When it failed for good.</param>
/// <param name="Error">What failed (the kind of failure).</param>
public sealed record FailedMailItem(
    Guid Id,
    string Template,
    DateTimeOffset FailedAt,
    string Error
);

/// <summary>The failed mails, for the admins.</summary>
public interface IFailedMails
{
    /// <summary>Lists the failed mails, newest first: those of the current tenant; in the host scope those of
    /// no tenant.</summary>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The failed mails.</returns>
    Task<IReadOnlyList<FailedMailItem>> ListAsync(CancellationToken cancellationToken);

    /// <summary>Queues the mail for sending again, with the current text, and removes it from the list.</summary>
    /// <param name="id">The failed mail.</param>
    /// <param name="cancellationToken">Cancels the action.</param>
    /// <returns><see langword="false"/> when there is no such failed mail.</returns>
    Task<bool> SendAgainAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Deletes the failed mail.</summary>
    /// <param name="id">The failed mail.</param>
    /// <param name="cancellationToken">Cancels the action.</param>
    /// <returns><see langword="false"/> when there is no such failed mail.</returns>
    Task<bool> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
