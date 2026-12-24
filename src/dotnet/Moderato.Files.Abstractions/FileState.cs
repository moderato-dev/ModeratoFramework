using System.Text.Json.Serialization;

namespace Moderato.Files.Abstractions;

/// <summary>How far a file is. Only a <see cref="Clean"/> file can be used.</summary>
[JsonConverter(typeof(JsonStringEnumConverter<FileState>))]
public enum FileState
{
    /// <summary>Waits for its content.</summary>
    Pending,

    /// <summary>The content is in and waits for the verdict of the scan.</summary>
    Scanning,

    /// <summary>Safe to use.</summary>
    Clean,

    /// <summary>Holds malware.</summary>
    Infected,

    /// <summary>The scan gave no verdict in time; it counts as unsafe.</summary>
    ScanFailed,
}
