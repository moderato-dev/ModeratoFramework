using Moderato.Results;

namespace Moderato.Files.Abstractions;

/// <summary>The files of a module's entities, wherever their records are kept. Checks no permissions: call it after the
/// module's own access rule (ADR-0059). Resolve it keyed by module name
/// (<c>[FromKeyedServices("events")] IFiles files</c>).</summary>
public interface IFiles
{
    /// <summary>Gives an uploaded file to <paramref name="owner"/>. The current user must have uploaded it for this
    /// action, and it must be clean. Takes effect moments after the caller's <c>SaveChanges</c>, through the outbox;
    /// without that save nothing happens. The same file for the same owner again is no error.</summary>
    Task<Result<StoredFile, FilePickUpError>> PickUpAsync(
        FileUpload upload,
        Guid fileId,
        FileOwner owner,
        CancellationToken cancellationToken);

    /// <summary>Deletes one file of <paramref name="owner"/>, with the caller's <c>SaveChanges</c>: for a file that is
    /// replaced or taken away.</summary>
    /// <param name="owner">The entity that owns it.</param>
    /// <param name="fileId">The file.</param>
    void Remove(FileOwner owner, Guid fileId);

    /// <summary>Deletes all files of <paramref name="owner"/>, with the caller's <c>SaveChanges</c>. Only needed for an
    /// owner whose files stay when it is deleted, or that is deleted without the change tracker
    /// (<c>ExecuteDelete</c>).</summary>
    /// <param name="owner">The entity that owns them.</param>
    void RemoveAll(FileOwner owner);

    /// <summary>Finds a file of <paramref name="owner"/>, e.g. to show its name.</summary>
    /// <returns>The file, or <see langword="null"/> when this owner has no such file (yet).</returns>
    Task<StoredFile?> FindAsync(FileOwner owner, Guid fileId, CancellationToken cancellationToken);

    /// <summary>Opens a clean file of <paramref name="owner"/> for the browser and records the download in the audit
    /// trail (<c>audit.files.downloaded</c>). When the policy audits reads of the owner's entity type, a download that
    /// cannot be recorded fails.</summary>
    /// <returns>The file, or <see langword="null"/> when this owner has no such clean file.</returns>
    Task<DeliveredFile?> DownloadAsync(FileOwner owner, Guid fileId, CancellationToken cancellationToken);

    /// <summary>Opens a variant of a clean image of <paramref name="owner"/>: same access as
    /// <see cref="DownloadAsync"/>, but not recorded in the audit trail.</summary>
    /// <param name="owner">The entity that owns it.</param>
    /// <param name="fileId">The file.</param>
    /// <param name="variant">The name of a variant of the upload (<see cref="FileUpload.Variants"/>).</param>
    /// <param name="cancellationToken">Cancels the download.</param>
    /// <returns>The variant, or <see langword="null"/> when this owner has no such clean file, the upload has no such
    /// variant, or it is not made yet (show a placeholder).</returns>
    Task<DeliveredFile?> DownloadVariantAsync(
        FileOwner owner,
        Guid fileId,
        string variant,
        CancellationToken cancellationToken);
}
