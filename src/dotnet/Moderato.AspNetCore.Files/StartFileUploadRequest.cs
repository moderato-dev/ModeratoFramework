using Moderato.Files.Abstractions;

namespace Moderato.AspNetCore.Files;

/// <summary>Starts an upload.</summary>
/// <param name="FileName">The name of the file, without a path.</param>
/// <param name="Size">Its size in bytes.</param>
public sealed record StartFileUploadRequest(string FileName, long Size);

/// <summary>An upload that may begin.</summary>
/// <param name="FileId">The ID of the file; send it with the action.</param>
/// <param name="ExpiresAt">Until when the content is accepted.</param>
/// <param name="Location">Where to <c>PUT</c> the content; <see langword="null"/> = <c>{fileId}/content</c> of this
/// app. After a <c>PUT</c> to the storage, <c>POST {fileId}/complete</c>.</param>
/// <param name="Headers">The headers the <c>PUT</c> must carry.</param>
public sealed record StartedFileUploadResponse(
    Guid FileId,
    DateTimeOffset ExpiresAt,
    Uri? Location,
    IReadOnlyDictionary<string, string> Headers
);

/// <summary>How far an upload is.</summary>
/// <param name="FileId">The ID of the file.</param>
/// <param name="Name">Its name.</param>
/// <param name="Size">Its size in bytes.</param>
/// <param name="State">Only a clean file can be used by the action.</param>
/// <param name="HasPreview">Whether <c>GET {fileId}/preview</c> shows it: a clean image.</param>
public sealed record FileUploadResponse(
    Guid FileId,
    string Name,
    long Size,
    FileState State,
    bool HasPreview
)
{
    internal static FileUploadResponse Of(StoredFile file) =>
        new(file.Id, file.Name, file.Size, file.State, file.HasPreview);
}
