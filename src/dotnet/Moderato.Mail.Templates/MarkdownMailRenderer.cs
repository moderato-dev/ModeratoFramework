using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

// Markdown mails: Fluid, then Markdown, then the code-owned layout. A mail in code (HTML written by the developer)
// keeps its own Render and gets no layout.
internal sealed class MarkdownMailRenderer(
    MailSandbox sandbox,
    IMailLayout layout
) : IMailRenderer
{
    public async Task<MailContent> RenderAsync(
        IMailTemplate mailType,
        MailContext context,
        CancellationToken cancellationToken)
    {
        if (mailType is not IMarkdownMail markdown)
            return mailType.Render(context);

        var text = markdown.Text(context.Recipient.Language);
        var style = layout is DefaultMailLayout standard
            ? standard.StyleOf(context)
            : new MailStyle("#2563eb", "#1f2937", "#f3f4f6", "#eff6ff");
        var subject = await sandbox.RenderSubjectAsync(text.Subject, context, mailType).ConfigureAwait(false);
        var body = await sandbox.RenderMarkdownAsync(text.Body, context, mailType).ConfigureAwait(false);
        var (html, plain) = MailMarkdown.Convert(body, style);
        return new MailContent(subject, layout.Text(plain, context), layout.Html(html, context, style));
    }
}
