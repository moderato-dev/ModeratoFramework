using Moderato.Files.Abstractions;

namespace Moderato.Files;

/// <summary>The blob port: bytes in and out by key. Only adapters implement it and only this package calls it; code
/// that needs files uses <see cref="IFileStorage"/>, which guards the tenant.</summary>
public interface IBlobStore
{
    /// <summary>Whether the storage signs links; if not, every download and upload goes through the app.</summary>
    bool CanCreateLinks { get; }

    /// <summary>Writes a blob, or replaces it; visible only when all bytes are in. Throws when the container is
    /// missing.</summary>
    Task WriteAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken);

    /// <summary>Writes a new blob and never replaces one, also when two writes run at once; visible only when all bytes
    /// are in. Throws when the container is missing.</summary>
    /// <returns><see langword="false"/> when the blob is already there; it stays as it was.</returns>
    Task<bool> TryCreateAsync(BlobLocation blob, Stream content, CancellationToken cancellationToken);

    /// <summary>Opens a blob. Throws when the container is missing.</summary>
    /// <returns>The content, or <see langword="null"/> when there is no such blob.</returns>
    Task<FileContent?> OpenReadAsync(BlobLocation blob, CancellationToken cancellationToken);

    /// <summary>Creates a signed link that reads one blob.</summary>
    /// <exception cref="NotSupportedException"><see cref="CanCreateLinks"/> is <see langword="false"/>.
    /// </exception>
    Task<Uri> CreateDownloadLinkAsync(BlobLocation blob, DownloadLink link, CancellationToken cancellationToken);

    /// <summary>Creates a signed link that writes one new blob, with <c>PUT</c>; it never replaces one.</summary>
    /// <returns>The link and the headers the request must carry.</returns>
    /// <exception cref="NotSupportedException"><see cref="CanCreateLinks"/> is <see langword="false"/>.</exception>
    Task<SignedUpload> CreateUploadLinkAsync(
        BlobLocation blob,
        UploadLink link,
        CancellationToken cancellationToken);

    /// <summary>Lists the blobs whose key starts with <paramref name="prefix"/>, which ends with <c>/</c>. Throws when
    /// the container is missing.</summary>
    IAsyncEnumerable<StoredBlob> ListAsync(
        BlobContainer container,
        string prefix,
        CancellationToken cancellationToken);

    /// <summary>Deletes a blob; no error when it is already gone.</summary>
    Task DeleteAsync(BlobLocation blob, CancellationToken cancellationToken);

    /// <summary>Whether the container exists.</summary>
    Task<bool> ContainerExistsAsync(BlobContainer container, CancellationToken cancellationToken);

    /// <summary>Creates a private container; no error when it exists.</summary>
    Task CreateContainerAsync(BlobContainer container, CancellationToken cancellationToken);
}

/// <summary>A container in real storage.</summary>
/// <param name="Account">The named account of the adapter (<c>Accounts:&lt;name&gt;</c>); <see langword="null"/> = its
/// default.</param>
/// <param name="Name">The container, bucket or directory name.</param>
public sealed record BlobContainer(string? Account, string Name)
{
    /// <summary>The name, with its account when it has one.</summary>
    public override string ToString() => Account is null ? $"'{Name}'" : $"'{Name}' (account '{Account}')";
}

/// <summary>One blob.</summary>
/// <param name="Container">Its container.</param>
/// <param name="Key">Its key; a <see cref="FilePath"/> as text.</param>
public sealed record BlobLocation(BlobContainer Container, string Key);

/// <summary>What a signed link carries.</summary>
/// <param name="ContentDisposition">The <c>Content-Disposition</c> header the storage answers with.</param>
/// <param name="ContentType">The <c>Content-Type</c> header the storage answers with.</param>
/// <param name="ExpiresAt">When the link stops working.</param>
public sealed record DownloadLink(string ContentDisposition, string ContentType, DateTimeOffset ExpiresAt);

/// <summary>What a signed upload accepts.</summary>
/// <param name="ContentType">The media type to store.</param>
/// <param name="Length">The number of bytes; a storage that can sign it refuses another length.</param>
/// <param name="ExpiresAt">When the link stops working.</param>
public sealed record UploadLink(string ContentType, long Length, DateTimeOffset ExpiresAt);

/// <summary>One blob of a list.</summary>
/// <param name="Key">Its key.</param>
/// <param name="LastModified">When it was written.</param>
public sealed record StoredBlob(string Key, DateTimeOffset LastModified);
