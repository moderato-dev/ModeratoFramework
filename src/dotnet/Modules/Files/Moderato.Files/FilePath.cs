using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;
using Moderato.MultiTenancy.Primitives;

namespace Moderato.Files;

/// <summary>Where a file lies in its container: <c>&lt;tenant&gt;/&lt;folder&gt;/&lt;file id&gt;</c>, without tenant
/// <c>&lt;folder&gt;/&lt;file id&gt;</c>. Built by <see cref="IFileStorage.CreatePath"/>, never by a handler; the file
/// record keeps its text, so another folder later only affects new files.</summary>
public sealed partial record FilePath : IParsable<FilePath>
{
    /// <summary>The pattern a folder matches; a GUID is not a folder.</summary>
    public const string FolderPattern = "^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?$";

    internal FilePath(TenantId? tenantId, string folder, Guid fileId)
    {
        if (!IsFolder(folder))
        {
            throw new ArgumentException(
                $"'{folder}' is not a folder: use lowercase letters, digits and inner hyphens, at most 63 characters "
                + "(floorplans).",
                nameof(folder));
        }

        if (fileId == Guid.Empty)
            throw new ArgumentException("A file needs an ID.", nameof(fileId));

        TenantId = tenantId;
        Folder = folder;
        FileId = fileId;
    }

    /// <summary>The tenant that owns the file; <see langword="null"/> for a file of the host itself.</summary>
    public TenantId? TenantId { get; }

    /// <summary>The folder, chosen by the upload definition.</summary>
    public string Folder { get; }

    /// <summary>The ID of the file.</summary>
    public Guid FileId { get; }

    /// <summary>The path as text: the key in the storage and in the file record.</summary>
    public override string ToString() =>
        $"{PrefixOf(TenantId, Folder)}{FileId:D}";

    internal static string PrefixOf(TenantId? tenantId, string folder) =>
        tenantId is { } tenant ? $"{tenant}/{folder}/" : $"{folder}/";

    /// <inheritdoc/>
    public static FilePath Parse(string s, IFormatProvider? provider) =>
        TryParse(s, provider, out var path)
            ? path
            : throw new FormatException($"'{s}' is not a file path (<tenant>/<folder>/<file id>).");

    /// <inheritdoc/>
    public static bool TryParse(
        [NotNullWhen(true)] string? s,
        IFormatProvider? provider,
        [MaybeNullWhen(false)] out FilePath result)
    {
        result = null;
        var segments = s?.Split('/') ?? [];
        if (segments.Length is not (2 or 3)
            || !IsFolder(segments[^2])
            || !Guid.TryParseExact(segments[^1], "D", out var fileId)
            || fileId == Guid.Empty)
        {
            return false;
        }

        TenantId? tenantId = null;
        if (segments.Length == 3)
        {
            if (!Guid.TryParseExact(segments[0], "D", out var tenant) || tenant == Guid.Empty)
                return false;

            tenantId = new TenantId(tenant);
        }

        result = new FilePath(tenantId, segments[^2], fileId);
        return true;
    }

    // A GUID as folder would make a path without tenant look like one with a tenant.
    private static bool IsFolder(string folder) => FolderRegex().IsMatch(folder) && !Guid.TryParse(folder, out _);

    [GeneratedRegex(@"^[a-z0-9](?:[a-z0-9-]{0,61}[a-z0-9])?\z", RegexOptions.CultureInvariant)]
    private static partial Regex FolderRegex();
}
