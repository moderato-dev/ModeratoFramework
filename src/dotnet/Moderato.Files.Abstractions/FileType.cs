using System.Diagnostics.CodeAnalysis;
using System.Text.RegularExpressions;

namespace Moderato.Files.Abstractions;

/// <summary>A kind of file: its media type and the extensions it may have. The media type a browser claims is never
/// used; the content is checked against <see cref="Signatures"/> when it arrives.</summary>
public sealed partial record FileType
{
    /// <summary>How many bytes of the content <see cref="Fits"/> looks at.</summary>
    public const int StartLength = 512;

    private const string Zip = "50 4B 03 04";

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
    public static FileType Pdf { get; } = new("application/pdf", "pdf") { Signatures = ["25 50 44 46 2D"] };

    /// <summary>PNG image.</summary>
    public static FileType Png { get; } =
        new("image/png", "png") { Signatures = ["89 50 4E 47 0D 0A 1A 0A"] };

    /// <summary>JPEG image.</summary>
    public static FileType Jpeg { get; } =
        new("image/jpeg", "jpg", "jpeg") { Signatures = ["FF D8 FF"] };

    /// <summary>WebP image.</summary>
    public static FileType Webp { get; } =
        new("image/webp", "webp") { Signatures = ["52 49 46 46 ?? ?? ?? ?? 57 45 42 50"] };

    /// <summary>Excel workbook.</summary>
    public static FileType Xlsx { get; } =
        new("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "xlsx") { Signatures = [Zip] };

    /// <summary>Word document.</summary>
    public static FileType Docx { get; } =
        new("application/vnd.openxmlformats-officedocument.wordprocessingml.document", "docx")
        {
            Signatures = [Zip],
        };

    // Below the types: static fields are filled in the order of the file.
    private static readonly FileType[] Known = [Pdf, Png, Jpeg, Webp, Xlsx];

    /// <summary>The media type.</summary>
    public string ContentType { get; }

    /// <summary>The extensions, lowercase without a dot.</summary>
    public IReadOnlyList<string> Extensions { get; }

    /// <summary>How the content starts, in hexadecimal bytes with <c>??</c> for any byte; one of them must match
    /// (<c>["?? ?? ?? ?? 66 74 79 70"]</c> for MP4). Empty for a type without a fixed start, such as CSV: then the
    /// content may only not be a program or one of the types known here.</summary>
    /// <exception cref="ArgumentException">One is not written that way, or is too long.</exception>
    public IReadOnlyList<string> Signatures
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            if (value.FirstOrDefault(signature => !SignatureRegex().IsMatch(signature)) is { } wrong)
            {
                throw new ArgumentException(
                    $"'{wrong}' is not a signature: write bytes in hexadecimal, ?? for any byte (25 50 44 46).",
                    nameof(value));
            }

            field = [.. value];
        }
    } = [];

    /// <summary>Whether content that starts like this can be this type; a renamed file is not.</summary>
    /// <param name="start">The first <see cref="StartLength"/> bytes, or all when it is shorter.</param>
    public bool Fits(ReadOnlySpan<byte> start) =>
        Signatures.Count > 0 ? HasSignature(start) : !IsProgram(start) && !IsKnown(start);

    /// <summary>The extension of a file name, lowercase without a dot; empty without one.</summary>
    /// <param name="fileName">The file name.</param>
    [SuppressMessage("Globalization", "CA1308", Justification = "Extensions are lowercase by convention.")]
    public static string ExtensionOf(string fileName) =>
        Path.GetExtension(fileName).TrimStart('.').ToLowerInvariant();

    private static bool IsKnown(ReadOnlySpan<byte> start)
    {
        foreach (var type in Known)
        {
            if (type.HasSignature(start))
                return true;
        }

        return false;
    }

    // Text can start with MZ too, but has no zero bytes.
    private static bool IsProgram(ReadOnlySpan<byte> start) =>
        start.StartsWith("\u007fELF"u8) || (start.StartsWith("MZ"u8) && start.Contains((byte)0));

    private static bool Matches(string signature, ReadOnlySpan<byte> start)
    {
        // Two characters per byte and a space between them.
        var length = (signature.Length + 1) / 3;
        if (start.Length < length)
            return false;

        for (var index = 0; index < length; index++)
        {
            var expected = signature.AsSpan(index * 3, 2);
            if (expected is not "??" && Convert.FromHexString(expected)[0] != start[index])
                return false;
        }

        return true;
    }

    private bool HasSignature(ReadOnlySpan<byte> start)
    {
        foreach (var signature in Signatures)
        {
            if (Matches(signature, start))
                return true;
        }

        return false;
    }

    [GeneratedRegex(@"^(?:[0-9A-F]{2}|\?\?)(?: (?:[0-9A-F]{2}|\?\?)){0,63}\z", RegexOptions.CultureInvariant)]
    private static partial Regex SignatureRegex();

    private static bool IsExtension(string extension) =>
        extension is { Length: > 0 and <= 16 } && extension.All(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9'));
}
