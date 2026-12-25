using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>Writes the mail from a mail type when it is sent. The default calls
/// <see cref="IMailTemplate.Render"/>; the templates package replaces it with Markdown and layouts.</summary>
public interface IMailRenderer
{
    /// <summary>Renders the mail, with the current text.</summary>
    /// <param name="mailType">The mail type with its data.</param>
    /// <param name="context">The context variables.</param>
    /// <param name="cancellationToken">Cancels the rendering.</param>
    /// <returns>The mail.</returns>
    Task<MailContent> RenderAsync(IMailTemplate mailType, MailContext context, CancellationToken cancellationToken);
}

internal sealed class CodeMailRenderer : IMailRenderer
{
    public Task<MailContent> RenderAsync(
        IMailTemplate mailType,
        MailContext context,
        CancellationToken cancellationToken) => Task.FromResult(mailType.Render(context));
}
