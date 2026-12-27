using Moderato.Files.Abstractions;

namespace Moderato.Files.EntityFrameworkCore;

internal sealed class FileRow
{
    public Guid Id { get; set; }

    public Guid? TenantId { get; set; }

    public string Module { get; set; } = string.Empty;

    public string Purpose { get; set; } = string.Empty;

    public string Container { get; set; } = string.Empty;

    public string Folder { get; set; } = string.Empty;

    public string Path { get; set; } = string.Empty;

    public string Name { get; set; } = string.Empty;

    public string ContentType { get; set; } = string.Empty;

    public long Size { get; set; }

    public string? Hash { get; set; }

    public FileState State { get; set; }

    public string UploadedBy { get; set; } = string.Empty;

    public DateTimeOffset StartedAt { get; set; }

    public DateTimeOffset UploadExpiresAt { get; set; }

    public string? OwnerType { get; set; }

    public string? OwnerId { get; set; }

    // Set by the pick-up; until then the content lies in the upload zone.
    public DateTimeOffset? PickedUpAt { get; set; }

    // When the cleanup first found no content; the record goes after the retention.
    public DateTimeOffset? MissingSince { get; set; }

    // From here on: the scan. When the content arrived.
    public DateTimeOffset? ReceivedAt { get; set; }

    public DateTimeOffset? ScanDeadline { get; set; }

    // When the scan goes on; while one attempt runs, when another may start. Null: nothing left to do.
    public DateTimeOffset? NextScanAt { get; set; }

    public DateTimeOffset? ScannedAt { get; set; }

    public string? ScannedWith { get; set; }

    public string? SignatureVersion { get; set; }

    public string? Threat { get; set; }

    // Set when infected content left the upload zone for the quarantine.
    public DateTimeOffset? QuarantinedAt { get; set; }

    public byte[] Version { get; set; } = [];

    public bool IsOwnedBy(FileOwner owner) => OwnerType == owner.EntityType && OwnerId == owner.EntityId;

    public StoredFile ToStoredFile() => new(Id, Name, ContentType, Size, Hash, State, UploadedBy);
}
