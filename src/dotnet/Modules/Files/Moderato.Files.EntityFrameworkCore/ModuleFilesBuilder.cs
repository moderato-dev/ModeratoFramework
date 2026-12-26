using System.Text.RegularExpressions;
using Moderato.Files.Abstractions;
using Moderato.Modularity;

namespace Moderato.Files.EntityFrameworkCore;

/// <summary>Registers the uploads and file owners of one module; see
/// <see cref="EntityFrameworkFiles.UseEntityFrameworkFiles"/>.</summary>
public sealed partial class ModuleFilesBuilder
{
    private readonly string _module;
    private readonly List<FileUpload> _uploads = [];
    private readonly Dictionary<Type, OwnerEntity> _owners = [];
    private string _storedIn;

    internal ModuleFilesBuilder(string module)
    {
        _module = module;
        _storedIn = module;
    }

    /// <summary>Keeps the file records in another module of the same host, the central files module; default the module
    /// itself. Handlers stay the same.</summary>
    /// <param name="module">The module that hosts them.</param>
    public ModuleFilesBuilder StoredIn(string module)
    {
        if (!ModuleName.IsValid(module))
            throw new ArgumentException($"'{module}' is not a module name ({ModuleName.Pattern}).", nameof(module));

        _storedIn = module;
        return this;
    }

    /// <summary>Registers what an upload action accepts; list every one, also for a host without endpoints: the cleanup
    /// works in their folders.</summary>
    /// <param name="upload">The definition.</param>
    /// <exception cref="ArgumentException">The purpose does not start with the module, is registered twice, or the
    /// limits are empty.</exception>
    public ModuleFilesBuilder Upload(FileUpload upload)
    {
        ArgumentNullException.ThrowIfNull(upload);
        if (!PurposeRegex().IsMatch(upload.Purpose)
            || !upload.Purpose.StartsWith($"{_module}.", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"'{upload.Purpose}' is not '{_module}.<kebab-case-name>' ({_module}.floorplan).",
                nameof(upload));
        }

        if (_uploads.Exists(other => other.Purpose == upload.Purpose))
            throw new ArgumentException($"Upload '{upload.Purpose}' is registered twice.", nameof(upload));

        if (upload.MaxSize <= 0 || upload.Types.Count == 0)
        {
            throw new ArgumentException(
                $"Upload '{upload.Purpose}' needs a maximum size and at least one file type.",
                nameof(upload));
        }

        if (upload.ScanDeadline < TimeSpan.FromMinutes(1) || upload.ScanDeadline > TimeSpan.FromHours(12))
        {
            throw new ArgumentException(
                $"Upload '{upload.Purpose}': the scan deadline must be 1 minute to 12 hours.",
                nameof(upload));
        }

        if (upload.Container is FileUploadOptions.ZoneContainer or FileUploadOptions.QuarantineContainer)
        {
            throw new ArgumentException(
                $"Upload '{upload.Purpose}': container '{upload.Container}' is kept for the upload zone or the "
                + "quarantine; choose another.",
                nameof(upload));
        }

        // '<folder>--<name>' is where variants live: the cleanup of a folder owns everything under that prefix.
        if (upload.Folder.Contains("--", StringComparison.Ordinal))
        {
            throw new ArgumentException(
                $"Upload '{upload.Purpose}': its folder '{upload.Folder}' may not contain '--'.",
                nameof(upload));
        }

        EnsureVariants(upload);
        _uploads.Add(upload);
        return this;
    }

    private static void EnsureVariants(FileUpload upload)
    {
        if (upload.Variants.Count == 0)
            return;

        if (upload.Types.Any(type => type.ContentType is not ("image/png" or "image/jpeg" or "image/webp")))
        {
            throw new ArgumentException(
                $"Upload '{upload.Purpose}' has variants: it accepts only PNG, JPEG and WebP.",
                nameof(upload));
        }

        foreach (var variant in upload.Variants)
        {
            if (!VariantNameRegex().IsMatch(variant.Name)
                || variant.FolderOf(upload.Folder).Length > 63
                || variant.MaxWidth is < 1 or > FileVariant.MaxSide
                || variant.MaxHeight is < 1 or > FileVariant.MaxSide)
            {
                throw new ArgumentException(
                    $"Upload '{upload.Purpose}': variant '{variant.Name}' needs a name of lowercase letters, digits "
                    + $"and hyphens (the folder plus '--' plus the name at most 63 characters) and sides of 1 to "
                    + $"{FileVariant.MaxSide} pixels.",
                    nameof(upload));
            }
        }

        if (upload.Variants.Select(variant => variant.Name).Distinct().Count() != upload.Variants.Count)
        {
            throw new ArgumentException(
                $"Upload '{upload.Purpose}' lists a variant name twice.",
                nameof(upload));
        }
    }

    /// <summary>Registers an entity that owns files. Deleting the row through the DbContext deletes its files; not with
    /// <c>ExecuteDelete</c>, which needs <see cref="IFiles.RemoveAll"/>. Type key and ID are those of
    /// <see cref="FileOwner"/>.</summary>
    public ModuleFilesBuilder Owner<TRow>(
        string entityType,
        Func<TRow, object> id,
        OwnerDeletion onDelete = OwnerDeletion.DeleteFiles)
        where TRow : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(entityType);
        ArgumentNullException.ThrowIfNull(id);
        var owner = new OwnerEntity(entityType, row => FileOwner.Of(entityType, id((TRow)row)), onDelete);
        if (!_owners.TryAdd(typeof(TRow), owner))
            throw new InvalidOperationException($"{typeof(TRow).Name} is registered as file owner twice.");

        return this;
    }

    internal FilesUse Build() => new(_module, _storedIn, [.. _uploads], _owners);

    [GeneratedRegex(@"^[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex VariantNameRegex();

    [GeneratedRegex(@"^[a-z][a-zA-Z0-9]*\.[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PurposeRegex();
}
