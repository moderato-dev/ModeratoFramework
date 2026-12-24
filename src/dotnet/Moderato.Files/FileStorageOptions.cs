namespace Moderato.Files;

/// <summary>The containers of the host, section <see cref="SectionName"/>; validated on start.</summary>
public sealed class FileStorageOptions
{
    /// <summary>The configuration section.</summary>
    public const string SectionName = "Moderato:Files";

    /// <summary>Who creates the containers. Required: the app does not start without a choice.</summary>
    public ContainerCreation? ContainerCreation { get; set; }

    /// <summary>How long a storage link works; 1 second to 1 hour.</summary>
    public TimeSpan DownloadLinkLifetime { get; set; } = TimeSpan.FromMinutes(1);

    /// <summary>The containers by the name upload definitions use (<c>documents</c>); at least one.</summary>
    public IDictionary<string, FileContainerOptions> Containers { get; } =
        new Dictionary<string, FileContainerOptions>(StringComparer.Ordinal);
}

/// <summary>One container.</summary>
public sealed class FileContainerOptions
{
    /// <summary>How its files reach the browser. Required: the app does not start without a choice.</summary>
    public FileDelivery? Delivery { get; set; }

    /// <summary>The container, bucket or directory in real storage; unset = the container's own name.</summary>
    public string? StorageName { get; set; }

    /// <summary>The named account of the adapter it lies in; unset = the default account.</summary>
    public string? Account { get; set; }
}
