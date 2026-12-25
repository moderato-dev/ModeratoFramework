using Moderato.Mail.Abstractions;

namespace Moderato.Mail.Templates;

/// <summary>Texts that win over the text in code, such as those an admin wrote (<c>Moderato.Modules.MailTemplates</c>).
/// Asked for every Markdown mail at the moment it is sent.</summary>
public interface IMailTextSource
{
    /// <summary>Finds the text of a mail type (its name) in a language; no tenant is the host scope.</summary>
    /// <returns>The text, or <see langword="null"/> to use the one in code.</returns>
    Task<MarkdownMailText?> FindAsync(
        string mailType,
        string language,
        Guid? tenantId,
        CancellationToken cancellationToken);
}
