using System.Buffers;
using System.Text.RegularExpressions;

namespace Moderato.Modules.Platform.Application;

// The list never shows what could repeat a field value: an error text is cut before the first quote, colon, bracket or
// line break. The full text is part of the content, behind its own permission.
internal static partial class ErrorSummary
{
    private const int MaxLength = 100;
    private static readonly SearchValues<char> Cuts = SearchValues.Create(":'\"`([{=\r\n");

    public static string Of(string error)
    {
        // A message dead letter reads "<subscription>.v<n>: <code>: <text>": the code is what the list shows.
        var prefixed = SubscriptionPrefix().Match(error);
        if (prefixed.Success)
            error = prefixed.Groups[1].Value;

        var cut = error.AsSpan().IndexOfAny(Cuts);
        var summary = (cut < 0 ? error : error[..cut]).Trim().TrimEnd('.', ',', ';', ' ');
        if (summary.Length > MaxLength)
            summary = summary[..MaxLength];

        return summary.Length == 0 ? "Failed" : summary;
    }

    [GeneratedRegex(@"^[^\s:]+\.v\d+: ([^\s:]+)(?=:)")]
    private static partial Regex SubscriptionPrefix();
}
