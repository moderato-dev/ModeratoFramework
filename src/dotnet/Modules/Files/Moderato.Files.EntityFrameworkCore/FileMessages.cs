using Moderato.Contracts;

namespace Moderato.Files.EntityFrameworkCore;

// The registry allows one publisher per event type: a CLR type per module (its DbContext), with the same JSON.
internal record FilePickedUp(Guid FileId, string OwnerType, string OwnerId) : IIntegrationEvent
{
    public static string MessageTypeOf(string module) => $"{module}.file-picked-up.v1";
}

internal sealed record ModuleFilePickedUp<TDbContext>(
    Guid FileId,
    string OwnerType,
    string OwnerId
) : FilePickedUp(FileId, OwnerType, OwnerId);

// Without a file ID: all files of the owner.
internal record FilesRemoved(string OwnerType, string OwnerId, Guid? FileId) : IIntegrationEvent
{
    public static string MessageTypeOf(string module) => $"{module}.files-removed.v1";
}

internal sealed record ModuleFilesRemoved<TDbContext>(
    string OwnerType,
    string OwnerId,
    Guid? FileId
) : FilesRemoved(OwnerType, OwnerId, FileId);
