using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

// Markdown mails: Fluid, then Markdown, then the code-owned layout. A mail in code (HTML written by the developer)
// keeps its own Render and gets no layout.
internal sealed class MarkdownMailRenderer(
    MailSandbox sandbox,
    IMailLayout layout,
    IOptions<MailLayoutOptions> layoutOptions,
    MailTemplates templates,
    ILogger<MarkdownMailRenderer> logger,
    IMailTextSource? texts = null
) : IMailRenderer
{
    public async Task<MailContent> RenderAsync(
        IMailTemplate mailType,
        MailContext context,
        CancellationToken cancellationToken)
    {
        if (mailType is not IMarkdownMail markdown)
            return mailType.Render(context);

        return await ChangedAsync(mailType, context, cancellationToken).ConfigureAwait(false)
            ?? await WriteAsync(markdown.Text(context.Recipient.Language), mailType, context).ConfigureAwait(false);
    }

    public async Task<MailContent> WriteAsync(MarkdownMailText text, IMailTemplate mailType, MailContext context)
    {
        var style = MailStyles.Of(layoutOptions.Value, context);
        var subject = await sandbox.RenderSubjectAsync(text.Subject, context, mailType).ConfigureAwait(false);
        var body = await sandbox.RenderMarkdownAsync(text.Body, context, mailType).ConfigureAwait(false);
        var (html, plain) = MailMarkdown.Convert(body, style);
        return new MailContent(subject, layout.Text(plain, context), layout.Html(html, context, style));
    }

    // A release can remove a field a stored text still uses, and real data can make a text too long: the original mail
    // is better than one with a hole, or none.
    private async Task<MailContent?> ChangedAsync(
        IMailTemplate mailType,
        MailContext context,
        CancellationToken cancellationToken)
    {
        if (texts is null || templates.Find(mailType.GetType()) is not { } registration)
            return null;

        var text = await texts
            .FindAsync(registration.Name, context.Recipient.Language, context.TenantId, cancellationToken)
            .ConfigureAwait(false);
        if (text is null)
            return null;

        if (MailTextEditing.Check(registration.Type, text).Count > 0)
        {
            logger.TextNoLongerFits(registration.Name, context.Recipient.Language);
            return null;
        }

        try
        {
            return await WriteAsync(text, mailType, context).ConfigureAwait(false);
        }
        catch (MailTextException exception)
        {
            logger.TextCannotBeWritten(exception, registration.Name, context.Recipient.Language);
            return null;
        }
    }
}

internal static partial class Log
{
    [LoggerMessage(
        1,
        LogLevel.Warning,
        "The changed text of mail {MailType} ({Language}) no longer fits the mail: the original text is sent")]
    public static partial void TextNoLongerFits(this ILogger logger, string mailType, string language);

    [LoggerMessage(
        2,
        LogLevel.Warning,
        "The changed text of mail {MailType} ({Language}) cannot be written with this data: the original text is sent")]
    public static partial void TextCannotBeWritten(
        this ILogger logger,
        Exception exception,
        string mailType,
        string language);
}
