using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

/// <summary>Texts that win over the text in code, such as those an admin wrote (<c>Moderato.Modules.MailTemplates</c>).
/// Asked for every Markdown mail at the moment it is sent.</summary>
public interface IMailTextSource
{
    /// <summary>Finds the text of a mail.</summary>
    /// <param name="mailType">The name of the mail type.</param>
    /// <param name="language">The language of the mail.</param>
    /// <param name="tenantId">The tenant the mail was queued in; <see langword="null"/> in the host scope.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The text, or <see langword="null"/> to use the one in code.</returns>
    Task<MarkdownMailText?> FindAsync(
        string mailType,
        string language,
        Guid? tenantId,
        CancellationToken cancellationToken);
}
