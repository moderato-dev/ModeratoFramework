using System.Text;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Moderato.Notifications;

// The body of a notification is Markdown (ADR-0071): bold, lists and links. No raw HTML; only http, https, mailto and
// tel links. The mail channel shows it as HTML, the push channel as plain text.
internal static class NotificationMarkdown
{
    private static readonly string[] Schemes = ["http", "https", "mailto", "tel"];

    private static readonly MarkdownPipeline Pipeline = new MarkdownPipelineBuilder().DisableHtml().Build();

    public static string ToHtml(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        var document = Markdown.Parse(markdown, Pipeline);
        foreach (var link in document.Descendants<LinkInline>().Where(l => !IsSafe(l.Url)))
            link.Url = string.Empty;

        foreach (var link in document.Descendants<AutolinkInline>().Where(l => !l.IsEmail && !IsSafe(l.Url)))
            link.Url = string.Empty;

        return Markdown.ToHtml(document, Pipeline).Trim();
    }

    public static string ToPlainText(string markdown)
    {
        ArgumentNullException.ThrowIfNull(markdown);
        return Markdown.ToPlainText(markdown, Pipeline).Trim();
    }

    // A value of a field is text, never Markdown or HTML.
    public static string EscapeValue(string value)
    {
        var result = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c is '\r' or '\n')
            {
                result.Append(' ');
                continue;
            }

            if ("\\`*_[]()<>#|~&".Contains(c, StringComparison.Ordinal))
                result.Append('\\');

            result.Append(c);
        }

        return result.ToString();
    }

    private static bool IsSafe(string? url) =>
        url is not null
        && (url.StartsWith('/', StringComparison.Ordinal) || url.StartsWith('#', StringComparison.Ordinal)
            || Uri.TryCreate(url, UriKind.Absolute, out var uri) && Schemes.Contains(uri.Scheme));
}
