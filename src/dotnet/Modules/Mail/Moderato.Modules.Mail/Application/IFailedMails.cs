using Moderato.Contracts;

namespace Moderato.Modules.Mail.Application;

/// <summary>A mail that failed after all attempts. Never the content or the recipient.</summary>
public sealed record FailedMailItem
{
    /// <summary>The failed mail.</summary>
    /// <example>0193f000-0000-7000-8000-000000000042</example>
    public required Guid Id { get; init; }

    /// <summary>The mail type.</summary>
    /// <example>identity.invitation</example>
    public required string Template { get; init; }

    /// <summary>When it failed for good.</summary>
    /// <example>2026-12-01T09:00:00+00:00</example>
    public required DateTimeOffset FailedAt { get; init; }

    /// <summary>What failed (the kind of failure).</summary>
    /// <example>MailRejectedException</example>
    public required string Error { get; init; }
}

/// <summary>The failed mails, for the admins.</summary>
public interface IFailedMails
{
    /// <summary>Lists the failed mails, newest first: those of the current tenant; in the host scope those of
    /// no tenant.</summary>
    /// <param name="page">The page.</param>
    /// <param name="cancellationToken">Cancels the query.</param>
    /// <returns>The failed mails.</returns>
    Task<PagedResult<FailedMailItem>> ListAsync(PageRequest page, CancellationToken cancellationToken);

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
