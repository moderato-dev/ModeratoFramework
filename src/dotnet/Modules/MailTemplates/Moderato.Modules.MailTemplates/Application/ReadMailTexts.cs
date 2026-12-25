using System.Globalization;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Localization;
using Moderato.AspNetCore.Identity;
using Moderato.Contracts;
using Moderato.Mail.Templates;
using Moderato.Modules.MailTemplates.Api;
using Moderato.Results;

namespace Moderato.Modules.MailTemplates.Application;

internal sealed class ReadMailTexts(
    EditableMails mails,
    IMailTextStore store,
    IMailTextSource source,
    MailTextEditing editing,
    IStringLocalizerFactory localizers,
    IServiceProvider services
)
{
    private readonly IStringLocalizer _texts = localizers.Create(typeof(MailTemplatesModule));

    public async Task<MailTextListResponse> ListAsync(MailTextScope scope, CancellationToken ct)
    {
        var changed = await store.ChangedAsync(scope.TenantId, ct);
        return new MailTextListResponse
        {
            Languages = mails.Languages,
            Mails =
            [
                .. mails.VisibleTo(scope.Editor).Select(mail => new MailTextListItem
                {
                    MailType = mail.Name,
                    Name = NameOf(mail),
                    Description = DescriptionOf(mail),
                    CanEdit = mails.IsEditableBy(mail.Name, scope.Editor),
                    ChangedLanguages =
                        [.. mails.Languages.Where(language => changed.Contains(new ChangedText(mail.Name, language)))],
                }),
            ],
        };
    }

    public async Task<Result<MailTextResponse, MailTextNotFoundError>> GetAsync(
        MailTextScope scope,
        string mailType,
        string language,
        CancellationToken ct)
    {
        if (mails.Find(mailType, language, scope.Editor) is not { } mail)
            return new MailTextNotFoundError(mailType, language);

        var stored = await store.CurrentAsync(scope.TenantId, mailType, language, ct);
        var original = editing.Original(mailType, language);
        var inUse = ((ChangedMailTexts)source).InUse(stored, mailType);
        var text = inUse?.ToText() ?? original;
        return new MailTextResponse
        {
            MailType = mail.Name,
            Name = NameOf(mail),
            Description = DescriptionOf(mail),
            Language = language,
            Languages = mails.Languages,
            CanEdit = mails.IsEditableBy(mailType, scope.Editor),
            Subject = text.Subject,
            Body = text.Body,
            Origin = inUse.ToOrigin(),
            IsOutdated = inUse is not null && editing.Check(mailType, text).Count > 0,
            OriginalSubject = original.Subject,
            OriginalBody = original.Body,
            Version = stored.FirstOrDefault(version => version.TenantId == scope.TenantId)?.Number ?? 0,
            Fields = [.. mail.Fields.Concat(MailTemplateCatalog.ContextVariables).Select(field => field.ToItem())],
        };
    }

    public async Task<Result<PagedResult<MailTextVersionItem>, MailTextNotFoundError>> VersionsAsync(
        MailTextScope scope,
        string mailType,
        string language,
        PageRequest page,
        CancellationToken ct)
    {
        if (mails.Find(mailType, language, scope.Editor) is null)
            return new MailTextNotFoundError(mailType, language);

        var versions = await store.VersionsAsync(scope.TenantId, mailType, language, page, ct);
        var names = await NamesAsync(versions.Items.Select(version => version.ChangedBy), ct);
        return versions.ToItems(names);
    }

    // An app gives a mail a name and description per language with these keys; else those of the code.
    private string NameOf(MailTemplateInfo mail) => Translated($"mail.{mail.Name}.name", mail.Name);

    private string DescriptionOf(MailTemplateInfo mail) =>
        Translated($"mail.{mail.Name}.description", mail.Description);

    private string Translated(string key, string fallback) =>
        _texts[key] is { ResourceNotFound: false } text ? text.Value : fallback;

    private async Task<IReadOnlyDictionary<string, string>> NamesAsync(
        IEnumerable<string?> userIds,
        CancellationToken ct)
    {
        var names = new Dictionary<string, string>(StringComparer.Ordinal);
        if (services.GetService<IAppUserStore>() is not { } users)
            return names;

        foreach (var userId in userIds.OfType<string>().Distinct(StringComparer.Ordinal))
        {
            if (AppUserId.TryParse(userId, CultureInfo.InvariantCulture, out var id)
                && await users.FindByIdAsync(id, ct) is { } user)
                names[userId] = user.DisplayName;
        }

        return names;
    }
}
