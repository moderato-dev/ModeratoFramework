using System.Buffers;

namespace Moderato.Modules.Platform.Application;

// The list never shows what could repeat a field value: an error text is cut before the first quote, colon, bracket or
// line break. The full text is part of the content, behind its own permission.
internal static class ErrorSummary
{
    private const int MaxLength = 100;
    private static readonly SearchValues<char> Cuts = SearchValues.Create(":'\"`([{=\r\n");

    public static string Of(string error)
    {
        var cut = error.AsSpan().IndexOfAny(Cuts);
        var summary = (cut < 0 ? error : error[..cut]).Trim().TrimEnd('.', ',', ';', ' ');
        if (summary.Length > MaxLength)
            summary = summary[..MaxLength];

        return summary.Length == 0 ? "Failed" : summary;
    }
}
