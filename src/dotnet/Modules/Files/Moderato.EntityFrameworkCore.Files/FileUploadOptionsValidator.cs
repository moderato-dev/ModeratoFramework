using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Moderato.Files;
using Moderato.Files.Abstractions;

namespace Moderato.EntityFrameworkCore.Files;

// Rules that span modules are checked here too: a module cannot see the others while it registers.
internal sealed class FileUploadOptionsValidator(
    IEnumerable<FilesUse> uses,
    IEnumerable<FilesHost> hosts,
    IOptions<FileStorageOptions> storage,
    IFileScanner? scanner
) : IValidateOptions<FileUploadOptions>
{
    private const string Section = FileUploadOptions.SectionName;
    private readonly FilesUse[] _uses = [.. uses];
    private readonly FilesHost[] _hosts = [.. hosts];

    public ValidateOptionsResult Validate(string? name, FileUploadOptions options)
    {
        string[] failures = [
            .. ProblemsOf(options),
            .. _uses.SelectMany(ProblemsOf),
            .. LateScans(options),
            .. SharedFolders(),
            .. MissingContainers(),
            .. MissingScanner(),
        ];
        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> ProblemsOf(FileUploadOptions options)
    {
        if (options.MaxSize is not > 0)
            yield return $"{Section}:{nameof(options.MaxSize)} is not set; choose the largest file in bytes.";

        if (options.AllowedExtensions.Count == 0
            || options.AllowedExtensions.Any(extension => FileType.ExtensionOf($"x.{extension}") != extension))
        {
            yield return $"{Section}:{nameof(options.AllowedExtensions)} must list the extensions the app accepts, "
                + "lowercase without a dot (pdf).";
        }

        if (options.UploadLifetime < TimeSpan.FromMinutes(1) || options.UploadLifetime > TimeSpan.FromDays(1))
            yield return $"{Section}:{nameof(options.UploadLifetime)} must be 1 minute to 1 day.";

        if (options.PickUpWindow < TimeSpan.FromHours(1)
            || options.PickUpWindow > TimeSpan.FromDays(30)
            || options.PickUpWindow <= options.UploadLifetime)
        {
            yield return $"{Section}:{nameof(options.PickUpWindow)} must be 1 hour to 30 days, and longer than "
                + $"{nameof(options.UploadLifetime)}.";
        }

        if (options.EvidenceRetention < TimeSpan.FromDays(1) || options.EvidenceRetention > TimeSpan.FromDays(365))
            yield return $"{Section}:{nameof(options.EvidenceRetention)} must be 1 day to 1 year.";

        if (options.OrphanRetention < TimeSpan.FromDays(1) || options.OrphanRetention > TimeSpan.FromDays(365))
            yield return $"{Section}:{nameof(options.OrphanRetention)} must be 1 day to 1 year.";
    }

    private IEnumerable<string> ProblemsOf(FilesUse use)
    {
        if (!_hosts.Any(host => host.Module == use.StoredIn && host.UsedBy.Contains(use.Module)))
        {
            yield return $"Module '{use.Module}' keeps its files in module '{use.StoredIn}', which does not keep them: "
                + $"add HostEntityFrameworkFiles<TDbContext>(\"{use.Module}\") to the messaging of '{use.StoredIn}'.";
        }

        foreach (var upload in use.Uploads.Where(upload => !Regex.IsMatch(upload.Folder, FilePath.FolderPattern)))
        {
            yield return $"Upload '{upload.Purpose}': '{upload.Folder}' is not a folder; use lowercase letters, digits "
                + "and inner hyphens (floorplans).";
        }
    }

    // The cleanup would delete a file that may still be scanned.
    private IEnumerable<string> LateScans(FileUploadOptions options) =>
        _uses.SelectMany(use => use.Uploads)
            .Where(upload => options.UploadLifetime + upload.ScanDeadline >= options.PickUpWindow)
            .Select(upload => $"Upload '{upload.Purpose}': its {nameof(FileUpload.ScanDeadline)} plus "
                + $"{nameof(options.UploadLifetime)} must be shorter than {Section}:{nameof(options.PickUpWindow)}.");

    // Skipping the scan is a choice too, and stays visible in the host's code.
    private IEnumerable<string> MissingScanner() => scanner is null
        ?
        [
            "No file scanner is chosen: call UseDefenderForStorage(), UseDevScanner() (Development and Testing) or "
            + "UseNoScanner() in AddModeratoFiles.",
        ]
        : [];

    // The cleanup deletes what has no record in a folder: a folder of two modules would lose files.
    private IEnumerable<string> SharedFolders() =>
        from use in _uses
        from upload in use.Uploads
        group use.Module by upload.Folder into folder
        let modules = folder.Distinct().ToArray()
        where modules.Length > 1
        select $"Folder '{folder.Key}' is used by modules {string.Join(" and ", modules)}; a folder belongs to one "
            + "module.";

    private IEnumerable<string> MissingContainers() =>
        _uses.SelectMany(use => use.Uploads)
            .Select(upload => upload.Container)
            .Append(FileUploadOptions.ZoneContainer)
            .Append(FileUploadOptions.QuarantineContainer)
            .Distinct()
            .Where(container => !storage.Value.Containers.ContainsKey(container))
            .Select(container => $"Container '{container}' is not configured; add "
                + $"{FileStorageOptions.SectionName}:{nameof(FileStorageOptions.Containers)}:{container}.");
}
