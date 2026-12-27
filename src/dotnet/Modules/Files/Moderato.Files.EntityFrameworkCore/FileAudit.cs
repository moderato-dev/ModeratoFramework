using Moderato.Auditing.Abstractions;
using Moderato.Auditing.Primitives;

namespace Moderato.Files.EntityFrameworkCore;

// Never the file name: it can hold personal data.
internal static class FileAudit
{
    public const string EntityType = "file";

    public const string Uploaded = "audit.files.uploaded";

    public const string PickedUp = "audit.files.picked-up";

    public const string Deleted = "audit.files.deleted";

    public const string Downloaded = "audit.files.downloaded";

    public const string Infected = "audit.files.infected";

    public const string ScanFailed = "audit.files.scan-failed";

    // The scan runs without a user: the uploader is a parameter.
    public static void RecordVerdict(this IAuditRecorder audit, string key, FileRow file)
    {
        var parameters = ParametersOf(file);
        parameters["uploadedBy"] = file.UploadedBy;
        parameters["scanner"] = file.ScannedWith!;
        if (file.Hash is { } hash)
            parameters["hash"] = hash;
        if (file.Threat is { } threat)
            parameters["threat"] = threat;
        if (file.SignatureVersion is { } version)
            parameters["signatureVersion"] = version;

        audit.Record(key, parameters, AuditCategory.Security, new AuditSubject(EntityType, $"{file.Id}"));
    }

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
