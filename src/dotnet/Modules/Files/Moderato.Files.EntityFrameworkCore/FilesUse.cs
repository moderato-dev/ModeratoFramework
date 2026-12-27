using Moderato.Files.Abstractions;

namespace Moderato.Files.EntityFrameworkCore;

// One module that has files, and where their records are kept.
internal sealed record FilesUse(
    string Module,
    string StoredIn,
    IReadOnlyList<FileUpload> Uploads,
    IReadOnlyDictionary<Type, OwnerEntity> Owners
)
{
    public void EnsureOwnerType(string entityType)
    {
        if (Owners.Values.All(owner => owner.EntityType != entityType))
        {
            throw new InvalidOperationException(
                $"Module '{Module}' has no file owner '{entityType}': register it with files.Owner<TRow>(\"{entityType}"
                + "\", row => row.Id), so its files are deleted with it.");
        }
    }

    public void EnsureUpload(FileUpload upload)
    {
        if (Uploads.All(other => other.Purpose != upload.Purpose))
        {
            throw new InvalidOperationException(
                $"Module '{Module}' did not register upload '{upload.Purpose}': add files.Upload(...).");
        }
    }
}

internal sealed record OwnerEntity(string EntityType, Func<object, FileOwner> OwnerOf, OwnerDeletion OnDelete);

// One module that keeps file records in its DbContext.
internal sealed record FilesHost(string Module, IReadOnlySet<string> UsedBy);
