using Moderato.Auditing.Abstractions;
using Moderato.Context;
using Moderato.Mail.Abstractions;
using Moderato.Modules.MailTemplates.Domain;
using Moderato.Results;

namespace Moderato.Modules.MailTemplates.Application;

internal sealed class ChangeMailText(
    EditableMails mails,
    IMailTextStore store,
    TryMailText trial,
    ICurrentUser user,
    TimeProvider time,
    IAuditScopeFactory audits
)
{
    public async Task<Result<long, ChangeMailTextError>> ChangeAsync(
        MailTextScope scope,
        string mailType,
        string language,
        MarkdownMailText text,
        long expectedVersion,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.mail-templates.text-changed");

        // What the preview cannot write is not saved either.
        var preview = await trial.PreviewAsync(scope, mailType, language, text, ct);
        if (preview.IsFailure)
            return preview.Failure;

        return await AddAsync(scope, mailType, language, text, expectedVersion, ct);
    }

    // Back to the text below this layer; the versions stay.
    public async Task<Result<long, ChangeMailTextError>> ResetAsync(
        MailTextScope scope,
        string mailType,
        string language,
        long expectedVersion,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.mail-templates.text-reset");

        return mails.Find(mailType, language, scope.Editor) is null
            ? new MailTextNotFoundError(mailType, language)
            : await AddAsync(scope, mailType, language, text: null, expectedVersion, ct);
    }

    private async Task<Result<long, ChangeMailTextError>> AddAsync(
        MailTextScope scope,
        string mailType,
        string language,
        MarkdownMailText? text,
        long expectedVersion,
        CancellationToken ct)
    {
        if (!mails.IsEditableBy(mailType, scope.Editor))
            return new MailTextNotEditableError(mailType);

        var stored = await store.CurrentAsync(scope.TenantId, mailType, language, ct);
        var current = stored.FirstOrDefault(version => version.TenantId == scope.TenantId);
        var number = current?.Number ?? 0;
        if (number != expectedVersion)
            return new StaleVersionError(expectedVersion, number);

        if (text is null && current?.Body is null)
            return number;

        var now = time.GetUtcNow();
        var added = await store.AddAsync(
            new MailTextVersion
            {
                Id = Guid.CreateVersion7(now),
                TenantId = scope.TenantId,
                MailType = mailType,
                Language = language,
                Number = number + 1,
                Subject = text?.Subject,
                Body = text?.Body,
                ChangedAt = now,
                ChangedBy = user.UserId,
            },
            ct);
        return added.IsSuccess ? number + 1 : added.Failure;
    }
}
