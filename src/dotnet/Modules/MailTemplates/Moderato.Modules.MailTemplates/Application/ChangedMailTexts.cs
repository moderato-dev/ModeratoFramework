using Moderato.Mail.Abstractions;
using Moderato.Mail.Templates;
using Moderato.Modules.MailTemplates.Domain;

namespace Moderato.Modules.MailTemplates.Application;

// The text a mail is sent with. A layer that may no longer change the mail does not count, whatever it stored.
internal sealed class ChangedMailTexts(
    IMailTextStore store,
    EditableMails mails
) : IMailTextSource
{
    public async Task<MarkdownMailText?> FindAsync(
        string mailType,
        string language,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        if (mails.EditorsOf(mailType) is null or MailTextEditors.None)
            return null;

        var stored = await store.CurrentAsync(tenantId, mailType, LanguageOf(language), cancellationToken)
            .ConfigureAwait(false);
        return InUse(stored, mailType)?.ToText();
    }

    public MailTextVersion? InUse(IReadOnlyList<MailTextVersion> stored, string mailType) =>
        stored
            .Where(text => text.Body is not null)
            .Where(text => mails.IsEditableBy(mailType, new MailTextScope(text.TenantId).Editor))
            .MaxBy(text => text.TenantId is not null);

    // nl-BE uses the text for nl, unless the app has one for nl-BE.
    private string LanguageOf(string language) =>
        mails.Languages.Contains(language) ? language : language.Split('-')[0];
}
