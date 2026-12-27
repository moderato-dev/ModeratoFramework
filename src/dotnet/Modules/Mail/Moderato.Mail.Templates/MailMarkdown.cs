using System.Text;
using Markdig;
using Markdig.Extensions.CustomContainers;
using Markdig.Extensions.Tables;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Moderato.Mail.Templates;

// Markdown to the HTML and the plain text of a mail. No raw HTML (ML-23); only http, https, mailto and tel links.
// Building blocks, also for admins: ::: button, ::: box and ::: details (a table).
internal static class MailMarkdown
{
    private static readonly string[] Schemes = ["http", "https", "mailto", "tel"];

    public static (string Html, string Text) Convert(string markdown, MailStyle style)
    {
        var pipeline = new MarkdownPipelineBuilder()
            .UsePipeTables()
            .UseCustomContainers()
            .DisableHtml()
            .Use(new BlocksExtension(style))
            .Build();
        var (document, html) = Render(markdown, pipeline, MakeLinksSafe);
        return (Styled(html, style), PlainText.Of(document));
    }

    // Throws MailTextException: nested deeper than the limit of Markdig.
    public static (MarkdownDocument Document, string Html) Render(
        string markdown,
        MarkdownPipeline pipeline,
        Action<MarkdownDocument>? change = null)
    {
        // Both steps have the limit: quotes stop the parser, unclosed brackets the renderer.
        try
        {
            var document = Markdown.Parse(markdown, pipeline);
            change?.Invoke(document);
            return (document, Markdown.ToHtml(document, pipeline));
        }
        catch (ArgumentException exception)
        {
            throw new MailTextException(
                new(MailTextProblemKind.Syntax, IsInSubject: false, exception.Message), exception);
        }
    }

    // The links MakeLinksSafe empties.
    public static IEnumerable<string> RefusedLinks(MarkdownDocument document) =>
        document.Descendants<LinkInline>().Where(link => !IsSafe(link.Url)).Select(link => link.Url ?? "")
            .Concat(document.Descendants<AutolinkInline>()
                .Where(link => !link.IsEmail && !IsSafe(link.Url)).Select(link => link.Url));

    private static void MakeLinksSafe(MarkdownDocument document)
    {
        foreach (var link in document.Descendants<LinkInline>())
        {
            if (!IsSafe(link.Url))
                link.Url = "";
        }

        foreach (var link in document.Descendants<AutolinkInline>())
        {
            if (!link.IsEmail && !IsSafe(link.Url))
                link.Url = "";
        }
    }

    private static bool IsSafe(string? url) =>
        url is not null
        && (url.StartsWith('/', StringComparison.Ordinal) || url.StartsWith('#', StringComparison.Ordinal)
            || Uri.TryCreate(url, UriKind.Absolute, out var uri) && Schemes.Contains(uri.Scheme));

    // Mail programs ignore style sheets, so the styles go inline.
    private static string Styled(string html, MailStyle style)
    {
        const string table = "<table width=\"100%\" cellpadding=\"8\" cellspacing=\"0\" "
            + "style=\"border-collapse:collapse\">";
        // word-break: a narrow column never splits its title in two.
        var header = $"<th align=\"left\" style=\"word-break:normal;border-bottom:2px solid {style.Brand}\">";
        return html
            .Replace("<img ", "<img style=\"max-width:100%;height:auto\" ", StringComparison.Ordinal)
            .Replace("<pre>", "<pre style=\"white-space:pre-wrap\">", StringComparison.Ordinal)
            .Replace("<table>", table, StringComparison.Ordinal)
            .Replace("<th>", header, StringComparison.Ordinal)
            .Replace("<td>", "<td style=\"border-bottom:1px solid #e5e7eb\">", StringComparison.Ordinal);
    }

    private sealed class BlocksExtension(
        MailStyle style
    ) : IMarkdownExtension
    {
        public void Setup(MarkdownPipelineBuilder pipeline)
        {
        }

        public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
        {
            if (renderer is HtmlRenderer html)
                html.ObjectRenderers.Replace<HtmlCustomContainerRenderer>(new BlockRenderer(style));
        }
    }

    private sealed class BlockRenderer(
        MailStyle style
    ) : HtmlObjectRenderer<CustomContainer>
    {
        protected override void Write(HtmlRenderer renderer, CustomContainer obj)
        {
            switch (obj.Info)
            {
                case "button" when obj.Descendants<LinkInline>().FirstOrDefault() is { } link:
                    renderer.Write("<table role=\"presentation\" cellpadding=\"0\" cellspacing=\"0\" ");
                    renderer.Write($"style=\"margin:16px 0\"><tr><td style=\"background:{style.Brand};");
                    renderer.Write("border-radius:4px\"><a href=\"").WriteEscapeUrl(link.Url);
                    renderer.Write("\" style=\"display:inline-block;padding:12px 24px;color:#ffffff;");
                    renderer.Write("text-decoration:none;font-weight:bold\">");
                    renderer.WriteChildren(link);
                    renderer.Write("</a></td></tr></table>");
                    break;
                case "box":
                    renderer.Write("<table role=\"presentation\" width=\"100%\" cellpadding=\"0\" ");
                    renderer.Write("cellspacing=\"0\" style=\"margin:16px 0\"><tr>");
                    renderer.Write($"<td style=\"background:{style.Box};");
                    renderer.Write($"border-left:4px solid {style.Brand};padding:12px 16px\">");
                    renderer.WriteChildren(obj);
                    renderer.Write("</td></tr></table>");
                    break;
                default:
                    renderer.WriteChildren(obj);
                    break;
            }
        }
    }

    private static class PlainText
    {
        public static string Of(MarkdownDocument document)
        {
            var text = new StringBuilder();
            Blocks(document, text);
            return text.ToString().Trim();
        }

        private static void Blocks(ContainerBlock container, StringBuilder text)
        {
            foreach (var block in container)
            {
                switch (block)
                {
                    case CustomContainer { Info: "button" } button
                        when button.Descendants<LinkInline>().FirstOrDefault() is { } link:
                        text.Append(Inlines(link)).Append(": ").Append(link.Url).Append("\n\n");
                        break;
                    case Table table:
                        foreach (var row in table.OfType<TableRow>())
                        {
                            text.AppendJoin(" | ", row.OfType<TableCell>().Select(c => Inlines(c).Trim())).Append('\n');
                        }

                        text.Append('\n');
                        break;
                    case ListBlock list:
                        var number = 1;
                        foreach (var item in list.OfType<ListItemBlock>())
                        {
                            var line = new StringBuilder();
                            Blocks(item, line);
                            var bullet = list.IsOrdered ? $"{number++}. " : "- ";
                            text.Append(bullet).Append(line.ToString().Trim()).Append('\n');
                        }

                        text.Append('\n');
                        break;
                    case ContainerBlock inner:
                        Blocks(inner, text);
                        break;
                    case LeafBlock { Inline: { } inline }:
                        text.Append(Inlines(inline)).Append("\n\n");
                        break;
                    case LeafBlock leaf:
                        text.Append(leaf.Lines.ToString()).Append("\n\n");
                        break;
                }
            }
        }

        private static string Inlines(ContainerInline container)
        {
            var text = new StringBuilder();
            foreach (var inline in container)
            {
                switch (inline)
                {
                    case LiteralInline literal:
                        text.Append(literal.Content.ToString());
                        break;
                    case CodeInline code:
                        text.Append(code.Content);
                        break;
                    case LineBreakInline:
                        text.Append('\n');
                        break;
                    case LinkInline link:
                        var label = Inlines(link);
                        text.Append(label);
                        if (!link.IsImage && !string.IsNullOrEmpty(link.Url) && label != link.Url)
                            text.Append(" (").Append(link.Url).Append(')');
                        break;
                    case AutolinkInline autolink:
                        text.Append(autolink.Url);
                        break;
                    case ContainerInline inner:
                        text.Append(Inlines(inner));
                        break;
                }
            }

            return text.ToString();
        }

        private static string Inlines(ContainerBlock block)
        {
            var text = new StringBuilder();
            foreach (var leaf in block.Descendants<LeafBlock>().Where(l => l.Inline is not null))
                text.Append(Inlines(leaf.Inline!)).Append(' ');

            return text.ToString();
        }
    }
}
