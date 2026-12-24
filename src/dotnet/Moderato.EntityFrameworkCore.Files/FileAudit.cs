using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.EntityFrameworkCore.Files;

// Never the file name: it can hold personal data.
internal static class FileAudit
{
    public const string EntityType = "file";

    public const string Uploaded = "audit.files.uploaded";

    public const string PickedUp = "audit.files.picked-up";

    public const string Deleted = "audit.files.deleted";

    public const string Downloaded = "audit.files.downloaded";

    public static void Record(this IAuditRecorder audit, string key, FileRow file) =>
        audit.Record(key, ParametersOf(file), AuditCategory.Change, new AuditSubject(EntityType, $"{file.Id}"));

    public static Dictionary<string, AuditValue> ParametersOf(FileRow file)
    {
        var parameters = new Dictionary<string, AuditValue>
        {
            ["fileId"] = $"{file.Id}",
            ["purpose"] = file.Purpose,
        };
        if (file.OwnerId is { } ownerId)
        {
            parameters["ownerType"] = file.OwnerType!;
            parameters["ownerId"] = ownerId;
        }

        return parameters;
    }
}
