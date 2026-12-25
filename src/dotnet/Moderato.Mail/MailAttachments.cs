using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Files.Abstractions;
using Moderato.Mail.Abstractions;

namespace Moderato.Mail;

/// <summary>Reads the files to attach when a mail is sent.</summary>
public interface IMailAttachmentSource
{
    /// <summary>Reads one file.</summary>
    /// <param name="file">The reference.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The attachment.</returns>
    /// <exception cref="MailSendException">Missing or not <c>Clean</c> yet: the job tries again.</exception>
    Task<OutgoingAttachment> OpenAsync(MailAttachmentRef file, CancellationToken cancellationToken);
}

// Files of the files package: only Clean ones (ADR-0059, ML-19). IFiles is the host's, found when a mail has files.
internal sealed class FilesMailAttachmentSource(
    IServiceProvider services
) : IMailAttachmentSource
{
    private static readonly HttpClient Storage = new();

    [SuppressMessage("Maintainability", "CA1508", Justification = "False positive on the FileDownload union.")]
    public async Task<OutgoingAttachment> OpenAsync(MailAttachmentRef file, CancellationToken cancellationToken)
    {
        var files = services.GetService<IFiles>()
            ?? throw new MailSendException("A mail has attachments but no files package is registered.");
        var owner = new FileOwner(file.OwnerType, file.OwnerId);
        var delivered = await files.DownloadAsync(owner, file.FileId, cancellationToken).ConfigureAwait(false);
        if (delivered is null || delivered.Download is FileMissing)
            throw new MailSendException("An attachment was not found.");

        if (delivered.File.State != FileState.Clean)
            throw new MailSendException($"An attachment is not clean ({delivered.File.State}).");

        byte[] bytes;
        if (delivered.Download is FileContent content)
            bytes = await ReadAsync(content.Stream, cancellationToken).ConfigureAwait(false);
        else if (delivered.Download is FileRedirect redirect)
            bytes = await Storage.GetByteArrayAsync(redirect.Location, cancellationToken).ConfigureAwait(false);
        else
            throw new MailSendException("An attachment was not found.");

        return new OutgoingAttachment(delivered.File.Name, delivered.File.ContentType, bytes);
    }

    private static async Task<byte[]> ReadAsync(Stream stream, CancellationToken cancellationToken)
    {
        await using (stream.ConfigureAwait(false))
        {
            using var buffer = new MemoryStream();
            await stream.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);
            return buffer.ToArray();
        }
    }
}
