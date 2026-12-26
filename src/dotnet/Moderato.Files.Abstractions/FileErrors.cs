using Moderato.Results;

namespace Moderato.Files.Abstractions;

/// <summary>Why a file is refused.</summary>
public static class FileErrors
{
    /// <summary>There is no such upload for this user and this action, or it expired.</summary>
    /// <param name="FileId">The ID.</param>
    public sealed record NotFound(Guid FileId) : NotFoundError("files.not-found");

    /// <summary>The action refers to a file that this user did not upload for it, or that is already used
    /// elsewhere.</summary>
    /// <param name="FileId">The ID.</param>
    public sealed record Unknown(Guid FileId) : InvalidReferenceError("files.unknown");

    /// <summary>The file is not clean (yet).</summary>
    /// <param name="State">How far it is.</param>
    public sealed record NotClean(FileState State) : StateConflictError("files.not-clean");

    /// <summary>The name is empty, too long or a path.</summary>
    /// <param name="Maximum">The most characters.</param>
    public sealed record InvalidName(int Maximum) : InvalidError("files.name-invalid");

    /// <summary>The file is empty.</summary>
    public sealed record Empty() : InvalidError("files.empty");

    /// <summary>The file is larger than this action accepts.</summary>
    /// <param name="Size">The size in bytes.</param>
    /// <param name="Maximum">The largest size in bytes.</param>
    public sealed record TooLarge(long Size, long Maximum) : InvalidError("files.too-large");

    /// <summary>This action does not accept this type.</summary>
    /// <param name="Extension">The extension of the file.</param>
    /// <param name="Allowed">The extensions it accepts.</param>
    public sealed record TypeNotAllowed(string Extension, string Allowed) : InvalidError("files.type-not-allowed");

    /// <summary>The content is not as long as the upload said when it started.</summary>
    /// <param name="Expected">The size it said, in bytes.</param>
    public sealed record SizeMismatch(long Expected) : InvalidError("files.size-mismatch");

    /// <summary>The content is not of the type its extension says: a renamed or damaged file.</summary>
    /// <param name="Extension">The extension of the file.</param>
    public sealed record ContentMismatch(string Extension) : InvalidError("files.content-mismatch");

    /// <summary>The image has too many pixels to make smaller versions of: a small
    /// file can hold a huge image.</summary>
    /// <param name="MaxPixels">The most pixels (width times height).</param>
    public sealed record ImageTooLarge(long MaxPixels) : InvalidError("files.image-too-large");

    /// <summary>The upload is completed, but the storage has no content.</summary>
    public sealed record NotUploaded() : StateConflictError("files.not-uploaded");

    /// <summary>The content is already in; a new version is a new upload.</summary>
    public sealed record AlreadyUploaded() : StateConflictError("files.already-uploaded");
}

/// <summary>Why an action cannot use a file.</summary>
public union FilePickUpError(FileErrors.Unknown, FileErrors.NotClean);

/// <summary>Why an upload cannot start.</summary>
public union FileUploadStartError(
    FileErrors.InvalidName,
    FileErrors.Empty,
    FileErrors.TooLarge,
    FileErrors.TypeNotAllowed);

/// <summary>Why content is refused.</summary>
public union FileContentError(
    FileErrors.NotFound,
    FileErrors.SizeMismatch,
    FileErrors.ContentMismatch,
    FileErrors.ImageTooLarge,
    FileErrors.NotUploaded,
    FileErrors.AlreadyUploaded);
