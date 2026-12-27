using Moderato.Auditing.Abstractions;
using Moderato.Context;
using Moderato.Modules.NotificationTemplates.Domain;
using Moderato.Notifications;
using Moderato.Results;

namespace Moderato.Modules.NotificationTemplates.Application;

internal sealed class ChangeTemplateText(
    EditableNotifications types,
    ITemplateTextStore store,
    TryTemplateText trial,
    ICurrentUser user,
    TimeProvider time,
    IAuditScopeFactory audits
)
{
    public async Task<Result<long, ChangeTemplateTextError>> ChangeAsync(
        TemplateTextScope scope,
        string typeKey,
        string channel,
        string language,
        NotificationTextOverride text,
        long expectedVersion,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.notification-templates.text-changed");

        // What the preview refuses is not saved either.
        var preview = await trial.PreviewAsync(scope, typeKey, channel, language, text);
        if (preview.IsFailure)
            return preview.Failure;

        return await AddAsync(scope, typeKey, channel, language, text, expectedVersion, ct);
    }

    // Back to the text below this layer; the versions stay.
    public async Task<Result<long, ChangeTemplateTextError>> ResetAsync(
        TemplateTextScope scope,
        string typeKey,
        string channel,
        string language,
        long expectedVersion,
        CancellationToken ct)
    {
        using var audit = audits.Begin("audit.notification-templates.text-reset");

        return types.Find(typeKey, channel, language, scope.Editor) is null
            ? new TemplateTextNotFoundError(typeKey, channel, language)
            : await AddAsync(scope, typeKey, channel, language, text: null, expectedVersion, ct);
    }

    private async Task<Result<long, ChangeTemplateTextError>> AddAsync(
        TemplateTextScope scope,
        string typeKey,
        string channel,
        string language,
        NotificationTextOverride? text,
        long expectedVersion,
        CancellationToken ct)
    {
        if (types.Find(typeKey, channel, language, scope.Editor) is null)
            return new TemplateTextNotFoundError(typeKey, channel, language);

        if (!types.IsEditableBy(typeKey, scope.Editor))
            return new TemplateTextNotEditableError(typeKey);

        var stored = await store.CurrentAsync(scope.TenantId, typeKey, channel, language, ct);
        var current = stored.FirstOrDefault(version => version.TenantId == scope.TenantId);
        var number = current?.Number ?? 0;
        if (number != expectedVersion)
            return new StaleVersionError(expectedVersion, number);

        if (text is null && current?.Body is null)
            return number;

        var now = time.GetUtcNow();
        var added = await store.AddAsync(
            new TemplateTextVersion
            {
                Id = Guid.CreateVersion7(now),
                TenantId = scope.TenantId,
                TypeKey = typeKey,
                Channel = channel,
                Language = language,
                Number = number + 1,
                Title = text?.Title,
                Body = text?.Body,
                ChangedAt = now,
                ChangedBy = user.UserId,
            },
            ct);
        return added.IsSuccess ? number + 1 : added.Failure;
    }
}
