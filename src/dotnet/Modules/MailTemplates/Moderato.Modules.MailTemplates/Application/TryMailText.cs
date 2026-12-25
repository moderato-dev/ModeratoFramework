using Microsoft.Extensions.DependencyInjection;
using Moderato.Mail.Abstractions;
using Moderato.Mail.Templates;
using Moderato.Results;

namespace Moderato.Modules.MailTemplates.Application;

// The preview and the test mail show a text before it is saved.
internal sealed class TryMailText(
    EditableMails mails,
    MailTextEditing editing,
    OwnMailAddress ownAddress,
    IMailTextStore store,
    [FromKeyedServices(MailTemplatesModule.ModuleName)] IMail mail
)
{
    public async Task<Result<MailContent, TryMailTextError>> PreviewAsync(
        MailTextScope scope,
        string mailType,
        string language,
        MarkdownMailText text,
        CancellationToken ct)
    {
        if (mails.Find(mailType, language, scope.Editor) is null)
            return (TryMailTextError)new MailTextNotFoundError(mailType, language);

        if (editing.Check(mailType, text) is [var problem, ..])
            return (TryMailTextError)new InvalidMailTextError(problem);

        // Without an address of its own the preview still has a name in "Hello ...".
        var reader = await ownAddress.FindAsync(ct) ?? new MailRecipient("user", "", "you@example.com");
        try
        {
            return await editing.PreviewAsync(mailType, text, language, reader, scope.TenantId, ct);
        }
        catch (MailTextException exception)
        {
            return (TryMailTextError)new InvalidMailTextError(exception.Problem);
        }
    }

    // Only ever to the admin: the request has no address.
    public async Task<Result<SendTestMailError>> SendAsync(
        MailTextScope scope,
        string mailType,
        string language,
        MarkdownMailText text,
        CancellationToken ct)
    {
        if (await ownAddress.FindAsync(ct) is not { } self)
            return (SendTestMailError)new NoOwnMailAddressError();

        var preview = await PreviewAsync(scope, mailType, language, text, ct);
        if (preview.IsFailure)
            return (SendTestMailError)preview.Error;

        var content = preview.Value;
        mail.To(self)
            .UseTemplate(new TestMail(content.Subject, content.Text, content.Html!))
            .InLanguage(language)
            .Queue();
        await store.SaveAsync(ct);
        return new Success();
    }
}
