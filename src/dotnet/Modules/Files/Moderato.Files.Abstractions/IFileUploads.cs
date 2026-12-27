using Moderato.Results;

namespace Moderato.Files.Abstractions;

/// <summary>The steps of an upload, for the endpoints of <c>MapFileUpload</c>; keyed by module name. Every step needs a
/// signed-in user and only sees that user's own uploads.</summary>
public interface IFileUploads
{
    /// <summary>Checks the file against the limits of the action and the host, and starts its record.</summary>
    Task<Result<StartedUpload, FileUploadStartError>> StartAsync(
        FileUpload upload,
        string fileName,
        long size,
        CancellationToken cancellationToken);

    /// <summary>Writes the content through the app and checks it against the record.</summary>
    Task<Result<StoredFile, FileContentError>> WriteAsync(
        FileUpload upload,
        Guid fileId,
        Stream content,
        CancellationToken cancellationToken);

    /// <summary>Checks the content the browser sent straight to the storage against the record. Again is no
    /// error.</summary>
    Task<Result<StoredFile, FileContentError>> CompleteAsync(
        FileUpload upload,
        Guid fileId,
        CancellationToken cancellationToken);

    /// <summary>Finds an upload, to follow its progress.</summary>
    /// <returns>The file, or <see langword="null"/> when this user has no such upload.</returns>
    Task<StoredFile?> FindAsync(FileUpload upload, Guid fileId, CancellationToken cancellationToken);

    /// <summary>Opens an image that no action picked up yet, for its uploader: always the content, never a storage
    /// link.</summary>
    /// <returns>The image, or <see langword="null"/> when this user has no such upload or it has no preview
    /// (<see cref="StoredFile.HasPreview"/>).</returns>
    Task<DeliveredFile?> PreviewAsync(FileUpload upload, Guid fileId, CancellationToken cancellationToken);
}

/// <summary>An upload that may begin.</summary>
/// <param name="FileId">The ID of the file; the action refers to it.</param>
/// <param name="ExpiresAt">Until when the content is accepted.</param>
/// <param name="Link">Where the browser sends the content; <see langword="null"/> = through the app.</param>
public sealed record StartedUpload(Guid FileId, DateTimeOffset ExpiresAt, SignedUpload? Link);

/// <summary>A signed link that accepts one blob, with <c>PUT</c>.</summary>
/// <param name="Location">The link; works for whoever holds it until it expires.</param>
/// <param name="Headers">The headers the request must carry.</param>
public sealed record SignedUpload(Uri Location, IReadOnlyDictionary<string, string> Headers);
