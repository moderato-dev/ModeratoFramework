using System.Globalization;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Options;

namespace Moderato.EntityFrameworkCore.Files;

// Bound by hand: Microsoft.Extensions.Configuration.Binder is not part of the base framework.
internal sealed class FileUploadOptionsSetup(
    IConfiguration configuration
) : IConfigureOptions<FileUploadOptions>
{
    public void Configure(FileUploadOptions options)
    {
        var section = configuration.GetSection(FileUploadOptions.SectionName);
        if (section[nameof(options.MaxSize)] is { Length: > 0 } maxSize)
            options.MaxSize = long.Parse(maxSize, CultureInfo.InvariantCulture);
        foreach (var extension in section.GetSection(nameof(options.AllowedExtensions)).GetChildren())
            options.AllowedExtensions.Add(extension.Value ?? string.Empty);

        options.UploadLifetime = Read(section, nameof(options.UploadLifetime)) ?? options.UploadLifetime;
        options.PickUpWindow = Read(section, nameof(options.PickUpWindow)) ?? options.PickUpWindow;
        options.EvidenceRetention = Read(section, nameof(options.EvidenceRetention)) ?? options.EvidenceRetention;
        if (section[nameof(options.IsScanningEnabled)] is { Length: > 0 } isEnabled)
            options.IsScanningEnabled = bool.Parse(isEnabled);
        options.OrphanRetention = Read(section, nameof(options.OrphanRetention)) ?? options.OrphanRetention;
    }

    private static TimeSpan? Read(IConfigurationSection section, string key) =>
        section[key] is { Length: > 0 } text ? TimeSpan.Parse(text, CultureInfo.InvariantCulture) : null;
}
