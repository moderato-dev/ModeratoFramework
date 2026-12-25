namespace Moderato.Files.Abstractions;

/// <summary>What is known about a file.</summary>
/// <param name="Id">The ID; the owning entity keeps it.</param>
/// <param name="Name">The name the user gave it.</param>
/// <param name="ContentType">The media type, from its extension.</param>
/// <param name="Size">The size in bytes.</param>
/// <param name="Hash">The SHA-256 of the content, lowercase hexadecimal; <see langword="null"/> until it is
/// uploaded.</param>
/// <param name="State">How far it is.</param>
/// <param name="UploadedBy">The ID of the user who uploaded it.</param>
public sealed record StoredFile(
    Guid Id,
    string Name,
    string ContentType,
    long Size,
    string? Hash,
    FileState State,
    string UploadedBy
)
{
    /// <summary>Whether the uploader may see it before the action is saved: a clean image of a kind browsers show,
    /// never SVG, which can hold script.</summary>
    public bool HasPreview => State == FileState.Clean
        && ContentType is ("image/png" or "image/jpeg" or "image/webp" or "image/gif" or "image/avif");
}

/// <summary>A file on its way to the browser.</summary>
/// <param name="File">The file.</param>
/// <param name="Download">Its content, or a redirect to the storage.</param>
public sealed record DeliveredFile(StoredFile File, FileDownload Download);
