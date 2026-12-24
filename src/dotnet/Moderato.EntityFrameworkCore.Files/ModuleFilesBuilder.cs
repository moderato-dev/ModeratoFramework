using System.Text.RegularExpressions;
using Moderato.Files.Abstractions;
using Moderato.Modularity;

namespace Moderato.EntityFrameworkCore.Files;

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

        if (upload.Container == FileUploadOptions.ZoneContainer)
        {
            throw new ArgumentException(
                $"Upload '{upload.Purpose}': container '{FileUploadOptions.ZoneContainer}' is the temporary zone; "
                + "choose another.",
                nameof(upload));
        }

        _uploads.Add(upload);
        return this;
    }

    /// <summary>Registers an entity that owns files. Deleting the row through the DbContext deletes its files; not with
    /// <c>ExecuteDelete</c>, which needs <see cref="IFiles.RemoveAll"/>.</summary>
    /// <typeparam name="TRow">The storage row of the entity.</typeparam>
    /// <param name="entityType">The entity type key, as in the audit policy (<c>event</c>).</param>
    /// <param name="id">Its ID, the same as in <see cref="FileOwner.Of"/>.</param>
    /// <param name="onDelete">What happens to its files when it is deleted.</param>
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

    [GeneratedRegex(@"^[a-z][a-zA-Z0-9]*\.[a-z0-9]+(?:-[a-z0-9]+)*\z", RegexOptions.CultureInvariant)]
    private static partial Regex PurposeRegex();
}
