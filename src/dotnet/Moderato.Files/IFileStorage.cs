using Moderato.Files.Abstractions;

namespace Moderato.Files;

/// <summary>The files of the current scope's tenant, in the containers the host configured. A path of another tenant
/// throws: files of one tenant never reach another. Checks no permissions: the owning module does (ADR-0059).
/// </summary>
public interface IFileStorage
{
    /// <summary>Builds the path of a new file of the current tenant.</summary>
    /// <param name="folder">The folder (<see cref="FilePath.FolderPattern"/>).</param>
    /// <param name="fileId">The ID of the file.</param>
    FilePath CreatePath(string folder, Guid fileId);

    /// <summary>Writes a file, or replaces it. The file is visible only when all bytes are in.</summary>
    /// <param name="container">The container name, as the host configures it.</param>
    /// <param name="path">The path of the file.</param>
    /// <param name="content">The bytes, read from the current position to the end.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    Task WriteAsync(string container, FilePath path, Stream content, CancellationToken cancellationToken);

    /// <summary>Writes a new file from the current position of <paramref name="content"/> and never replaces one.
    /// The file is visible only when all bytes are in.</summary>
    /// <returns><see langword="false"/> when the file is already there; it stays as it was.</returns>
    Task<bool> TryCreateAsync(string container, FilePath path, Stream content, CancellationToken cancellationToken);

    /// <summary>Opens a file for the server itself (scan, preview), whatever the delivery of the container.</summary>
    /// <returns>The content, or <see langword="null"/> when there is no such file.</returns>
    Task<FileContent?> OpenReadAsync(string container, FilePath path, CancellationToken cancellationToken);

    /// <summary>Gives a file to the browser, as the container's <see cref="FileDelivery"/> says.</summary>
    /// <returns>The content, a redirect or <see cref="FileMissing"/>. A redirect does not check that the file
    /// exists.</returns>
    Task<FileDownload> DownloadAsync(
        string container,
        FilePath path,
        FileDownloadHeaders headers,
        CancellationToken cancellationToken);

    /// <summary>Asks the scanner of the host once about a file of <paramref name="size"/> bytes, whose content arrived
    /// at <paramref name="receivedAt"/>.</summary>
    /// <exception cref="InvalidOperationException">The host chose no scanner.</exception>
    Task<FileScanResult> ScanAsync(
        string container,
        FilePath path,
        long size,
        DateTimeOffset receivedAt,
        CancellationToken cancellationToken);

    /// <summary>Deletes a file; no error when it is already gone.</summary>
    Task DeleteAsync(string container, FilePath path, CancellationToken cancellationToken);

    /// <summary>Creates a signed link the browser uploads one new file with.</summary>
    /// <returns>The link, or <see langword="null"/> when the storage has no links: upload through the app.</returns>
    Task<SignedUpload?> CreateUploadLinkAsync(
        string container,
        FilePath path,
        UploadLink link,
        CancellationToken cancellationToken);

    /// <summary>Lists the files of the current tenant in one folder. What is not a file of this package is left
    /// out.</summary>
    /// <param name="container">The container name, as the host configures it.</param>
    /// <param name="folder">The folder.</param>
    /// <param name="cancellationToken">Cancels the list.</param>
    IAsyncEnumerable<ListedFile> ListAsync(string container, string folder, CancellationToken cancellationToken);

    /// <summary>Lists the files of the current tenant in every folder whose name starts with
    /// <paramref name="folderPrefix"/>.</summary>
    /// <param name="container">The container name, as the host configures it.</param>
    /// <param name="folderPrefix">The start of the folder names.</param>
    /// <param name="cancellationToken">Cancels the list.</param>
    IAsyncEnumerable<ListedFile> ListFoldersAsync(
        string container,
        string folderPrefix,
        CancellationToken cancellationToken);
}

/// <summary>One file of a list.</summary>
/// <param name="Path">Its path.</param>
/// <param name="LastModified">When it was written.</param>
public sealed record ListedFile(FilePath Path, DateTimeOffset LastModified);
