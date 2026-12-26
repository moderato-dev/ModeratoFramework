namespace Moderato.Files.Abstractions;

/// <summary>What one upload action accepts and where its files end up; one per action, in code. The host's limits are
/// the ceiling, an action can only be stricter. The module registers it with <c>files.Upload(...)</c>.</summary>
/// <param name="Purpose">What the file is for, <c>&lt;module&gt;.&lt;kebab-case-name&gt;</c> (<c>events.floorplan</c>):
/// an action only picks up files that were uploaded for it.</param>
public sealed record FileUpload(string Purpose)
{
    /// <summary>The container of the file once an action picked it up, by the name the host configures.</summary>
    public required string Container { get; init; }

    /// <summary>The folder in that container (<c>floorplans</c>); a folder belongs to one module. Another folder later
    /// only affects new files.</summary>
    public required string Folder { get; init; }

    /// <summary>The largest file, in bytes: <c>10.Megabytes</c>.</summary>
    public required long MaxSize { get; init; }

    /// <summary>The file types it accepts; everything else is refused.</summary>
    public required IReadOnlyList<FileType> Types { get; init; }

    /// <summary>How long the scan may take; then the file is <see cref="FileState.ScanFailed"/> and has to be uploaded
    /// again. 1 minute to 12 hours; default 15 minutes.</summary>
    public TimeSpan ScanDeadline { get; init; } = TimeSpan.FromMinutes(15);

    /// <summary>How the browser sends the file.</summary>
    public FileTransfer Transfer { get; init; } = FileTransfer.ThroughApp;

    /// <summary>The smaller copies of an image that are made once the file is clean (<c>thumbnail</c>,
    /// <c>card</c>); empty = none. Only names from this list can be asked for, so nobody can make the server create
    /// endless versions.</summary>
    public IReadOnlyList<FileVariant> Variants { get; init; } = [];
}

/// <summary>A named size of an image: it fits in the box and keeps its proportions, never grows. It is re-encoded as
/// WebP without metadata (location, camera), so the content is no longer the uploaded content.</summary>
/// <param name="Name">The name, lowercase letters, digits and inner hyphens (<c>thumbnail</c>).</param>
/// <param name="MaxWidth">The widest the variant gets, in pixels.</param>
/// <param name="MaxHeight">The highest the variant gets, in pixels.</param>
public sealed record FileVariant(string Name, int MaxWidth, int MaxHeight)
{
    /// <summary>The largest side of a variant, in pixels.</summary>
    public const int MaxSide = 4096;

    /// <summary>The media type of every variant.</summary>
    public const string ContentType = "image/webp";

    /// <summary>The folder a variant lies in: the folder of the upload, two hyphens and the name.</summary>
    /// <param name="folder">The folder of the upload.</param>
    public string FolderOf(string folder) => $"{folder}--{Name}";
}

/// <summary>How the browser sends a file.</summary>
public enum FileTransfer
{
    /// <summary>To the app, which writes it to the storage: simple, for small files.</summary>
    ThroughApp,

    /// <summary>Straight to the storage with a short-lived signed link, for large files. A storage without links (the
    /// file system) falls back to <see cref="ThroughApp"/>.</summary>
    DirectToStorage,
}
