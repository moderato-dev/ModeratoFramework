using System.Diagnostics.CodeAnalysis;

namespace Moderato.Files.Abstractions;

/// <summary>A kind of file: its media type and the extensions it may have. The media type a browser claims is never
/// used.</summary>
public sealed record FileType
{
    /// <summary>Defines a type the framework does not know.</summary>
    /// <param name="contentType">The media type (<c>text/csv</c>).</param>
    /// <param name="extensions">Its extensions, lowercase without a dot (<c>csv</c>); at least one.</param>
    public FileType(string contentType, params string[] extensions)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(contentType);
        ArgumentNullException.ThrowIfNull(extensions);
        if (extensions.Length == 0 || extensions.Any(extension => !IsExtension(extension)))
        {
            throw new ArgumentException(
                "List at least one extension, lowercase letters and digits without a dot (csv).",
                nameof(extensions));
        }

        ContentType = contentType;
        Extensions = [.. extensions];
    }

    /// <summary>PDF.</summary>
    public static FileType Pdf { get; } = new("application/pdf", "pdf");

    /// <summary>PNG image.</summary>
    public static FileType Png { get; } = new("image/png", "png");

    /// <summary>JPEG image.</summary>
    public static FileType Jpeg { get; } = new("image/jpeg", "jpg", "jpeg");

    /// <summary>WebP image.</summary>
    public static FileType Webp { get; } = new("image/webp", "webp");

    /// <summary>Excel workbook.</summary>
    public static FileType Xlsx { get; } =
        new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "xlsx");

    /// <summary>Word document.</summary>
    public static FileType Docx { get; } =
        new("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "docx");

    /// <summary>The media type.</summary>
    public string ContentType { get; }

    /// <summary>The extensions, lowercase without a dot.</summary>
    public IReadOnlyList<string> Extensions { get; }

    /// <summary>The extension of a file name, lowercase without a dot; empty without one.</summary>
    /// <param name="fileName">The file name.</param>
    [SuppressMessage("Globalization", "CA1308", Justification = "Extensions are lowercase by convention.")]
    public static string ExtensionOf(string fileName) =>
        Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

    private static bool IsExtension(string extension) =>
        extension is { Length: > 0 and <= 16 } && extension.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9'));
}
