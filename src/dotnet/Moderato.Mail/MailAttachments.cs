using System.Diagnostics.CodeAnalysis;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Files.Abstractions;
using Moderato.Mail.Abstractions;
using Moderato.MultiTenancy.Abstractions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Mail;

/// <summary>Reads the files to attach when a mail is sent.</summary>
public interface IMailAttachmentSource
{
    /// <summary>Reads one file.</summary>
    /// <param name="file">The reference.</param>
    /// <param name="tenantId">The tenant the mail was queued in, or <see langword="null"/> for the host scope.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <exception cref="MailSendException">Missing or not <c>Clean</c> yet: the job tries again.</exception>
    Task<OutgoingAttachment> OpenAsync(MailAttachmentRef file, Guid? tenantId, CancellationToken cancellationToken);
}

// Files of the files package: only Clean ones (ADR-0059, ML-19). IFiles is keyed per module and scoped: open a scope
// in the mail's tenant and ask for the module's.
internal sealed class FilesMailAttachmentSource(
    IServiceScopeFactory scopes
) : IMailAttachmentSource
{
    private static readonly HttpClient Storage = new();

    public async Task<OutgoingAttachment> OpenAsync(
        MailAttachmentRef file,
        Guid? tenantId,
        CancellationToken cancellationToken)
    {
        var scope = scopes.CreateAsyncScope();
        await using (scope.ConfigureAwait(false))
        {
            using var inTenant = tenantId is { } tenant ? EnterTenant(tenant, scope.ServiceProvider) : null;
            var files = scope.ServiceProvider.GetKeyedService<IFiles>(file.Module)
                ?? throw new MailSendException("A mail has attachments but its files module is not registered.");
            return await ReadAsync(files, file, cancellationToken).ConfigureAwait(false);
        }
    }

    // Fails closed: without tenant scope the read would run in the host scope.
    private static IDisposable EnterTenant(Guid tenant, IServiceProvider scope)
    {
        var headers = new Dictionary<string, string> { [ContextHeaders.TenantId] = new TenantId(tenant).ToString() };
        var restored = scope.GetService<IContextPropagator>()?.Restore(headers, scope);
        if (restored is not null && scope.GetService<ITenantContext>()?.TenantId == new TenantId(tenant))
            return restored;

        restored?.Dispose();
        throw new MailSendException("A tenant mail has attachments but no tenant scope is possible.");
    }

    [SuppressMessage("Maintainability", "CA1508", Justification = "False positive on the FileDownload union.")]
    private static async Task<OutgoingAttachment> ReadAsync(
        IFiles files,
        MailAttachmentRef file,
        CancellationToken cancellationToken)
    {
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
