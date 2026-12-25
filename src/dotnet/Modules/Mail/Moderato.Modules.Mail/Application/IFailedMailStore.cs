namespace Moderato.Modules.Mail.Application;

// Keeps the failed mails for the jobs; the admins use IFailedMails.
internal interface IFailedMailStore
{
    Task AddAsync(string template, string error, Guid? tenantId, string payload, CancellationToken ct);

    Task<int> RemoveOlderThanAsync(TimeSpan retention, CancellationToken cancellationToken);
}
