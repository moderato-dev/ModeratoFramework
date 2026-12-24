using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace Moderato.Files;

internal sealed partial class FileStorageOptionsValidator(
    bool hasTenantIsolation
) : IValidateOptions<FileStorageOptions>
{
    private const string Section = FileStorageOptions.SectionName;
    private static readonly TimeSpan MaxLinkLifetime = TimeSpan.FromHours(1);

    public ValidateOptionsResult Validate(string? name, FileStorageOptions options)
    {
        string[] failures = [.. ProblemsOf(options), .. options.Containers.SelectMany(ProblemsOf)];
        return failures.Length == 0 ? ValidateOptionsResult.Success : ValidateOptionsResult.Fail(failures);
    }

    private static IEnumerable<string> ProblemsOf(FileStorageOptions options)
    {
        if (options.ContainerCreation is not { } creation || !Enum.IsDefined(creation))
        {
            yield return $"{Section}:{nameof(options.ContainerCreation)} is not set. Choose Check (the infrastructure "
                + "creates the containers, the app stops when one is missing) or Create (the app creates them).";
        }

        if (options.DownloadLinkLifetime < TimeSpan.FromSeconds(1) || options.DownloadLinkLifetime > MaxLinkLifetime)
        {
            yield return $"{Section}:{nameof(options.DownloadLinkLifetime)} is {options.DownloadLinkLifetime}; use "
                + "1 second to 1 hour.";
        }

        if (options.Containers.Count == 0)
            yield return $"{Section}:{nameof(options.Containers)} is empty; list at least one container.";
    }

    private IEnumerable<string> ProblemsOf(KeyValuePair<string, FileContainerOptions> container)
    {
        var key = $"{Section}:{nameof(FileStorageOptions.Containers)}:{container.Key}";
        if (container.Value.Delivery is not { } delivery || !Enum.IsDefined(delivery))
        {
            yield return $"{key}:{nameof(FileContainerOptions.Delivery)} is not set. Choose Stream (the app streams "
                + "the file; needed for storage in a private network) or Redirect (a short-lived storage link).";
        }

        var storageName = FileContainers.StorageNameOf(container.Key, container.Value);
        if (!StorageNameRegex().IsMatch(storageName))
        {
            yield return $"{key}: '{storageName}' is not a container name in every storage; use 3 to 63 lowercase "
                + $"letters, digits and single inner hyphens, or set {nameof(FileContainerOptions.StorageName)}.";
        }
        else if (hasTenantIsolation && storageName.Length > FileContainers.MaxStorageNameLengthPerTenant)
        {
            yield return $"{key}: '{storageName}' is too long for tenants with their own containers, whose names end "
                + $"with the tenant ID; use at most {FileContainers.MaxStorageNameLengthPerTenant} characters.";
        }
    }

    [GeneratedRegex(@"^(?=.{3,63}\z)[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex StorageNameRegex();
}
