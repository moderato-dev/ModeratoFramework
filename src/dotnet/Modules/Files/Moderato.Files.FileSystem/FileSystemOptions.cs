namespace Moderato.Files.FileSystem;

/// <summary>Settings of the file system adapter, section <see cref="SectionName"/>.</summary>
public sealed class FileSystemOptions
{
    /// <summary>The configuration section; a named account is under <c>Accounts:&lt;name&gt;</c>.</summary>
    public const string SectionName = "Moderato:Files:FileSystem";

    /// <summary>The directory with a directory per container, absolute or relative to the content root. Required; never
    /// a directory the web server serves.</summary>
    public string? RootPath { get; set; }
}
