namespace Moderato.EntityFrameworkCore.Files;

/// <summary>The limits of the host for all uploads, section <see cref="SectionName"/>; validated on start. An upload
/// definition can only be stricter.</summary>
public sealed class FileUploadOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Files:Uploads";

    /// <summary>The container every upload goes to first, until an action picks the file up. The host configures it as
    /// any other container.</summary>
    public const string ZoneContainer = "uploads";

    /// <summary>The container infected files are moved to, as evidence: no endpoint reads it. The host configures it as
    /// any other container.</summary>
    public const string QuarantineContainer = "quarantine";

    /// <summary>The largest file, in bytes. Required: the app does not start without a choice.</summary>
    public long? MaxSize { get; set; }

    /// <summary>The extensions the app accepts at all, without a dot (<c>pdf</c>). Required.</summary>
    public IList<string> AllowedExtensions { get; } = [];

    /// <summary>How long the content of a started upload is accepted, and a signed upload link works; 1 minute to 1
    /// day.</summary>
    public TimeSpan UploadLifetime { get; set; } = TimeSpan.FromHours(1);

    /// <summary>How long a file waits for its action before the cleanup deletes it; 1 hour to 30 days, and longer than
    /// <see cref="UploadLifetime"/>.</summary>
    public TimeSpan PickUpWindow { get; set; } = TimeSpan.FromHours(24);

    /// <summary>How long an infected file and its record stay in the quarantine before the cleanup deletes them; 1 day
    /// to 1 year.</summary>
    public TimeSpan EvidenceRetention { get; set; } = TimeSpan.FromDays(30);

    /// <summary>Runs the scans of new uploads in this host. Off: another host with the same modules, such as the
    /// worker, must run them, or no file ever becomes clean.</summary>
    public bool IsScanningEnabled { get; set; } = true;

    /// <summary>How long the cleanup leaves content without a record, or a record without content, before it deletes
    /// it; 1 day to 1 year. Long enough to restore a backup.</summary>
    public TimeSpan OrphanRetention { get; set; } = TimeSpan.FromDays(7);
}
