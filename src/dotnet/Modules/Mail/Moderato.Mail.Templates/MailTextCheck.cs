using System.Text.RegularExpressions;
using Fluid;
using Fluid.Ast;
using Markdig;
using Markdig.Syntax;
using Markdig.Syntax.Inlines;

namespace Moderato.Mail.Templates;

// What an admin may write is less than what code may: known fields only, and nothing that can grow without limit
// (ranges, assign and capture, filters that repeat text).
internal static class MailTextCheck
{
    // A list in a list in a list; every deeper loop multiplies the mail.
    private const int MaxLoopDepth = 3;

    private static readonly HashSet<string> Tags =
        new(["if", "unless", "case", "for", "break", "continue", "comment", "raw"], StringComparer.Ordinal);

    private static readonly HashSet<string> Filters = new(
        [
            "abs", "capitalize", "ceil", "compact", "date", "default", "divided_by", "downcase", "first", "floor",
            "format_date", "format_number", "join", "last", "minus", "plus", "reverse", "round", "size", "sort",
            "strip", "times", "truncate", "truncatewords", "uniq", "upcase",
        ],
        StringComparer.Ordinal);

    private static readonly FluidParser Parser = CreateParser();

    private static readonly MarkdownPipeline WithHtml = new MarkdownPipelineBuilder()
        .UsePipeTables()
        .UseCustomContainers()
        .Build();

    // Stands for a value in an address. An address that starts with one is checked when the mail is sent.
    private const string Value = "mail-field";

    private static readonly Regex Outputs = new(@"\{\{.*?\}\}", RegexOptions.NonBacktracking | RegexOptions.Singleline);

    private static readonly Regex TagParts = new(@"\{%.*?%\}", RegexOptions.NonBacktracking | RegexOptions.Singleline);

    public static IEnumerable<MailTextProblem> Of(string text, bool isSubject, IReadOnlyList<MailModelField> fields)
    {
        if (string.IsNullOrWhiteSpace(text))
            return [new(MailTextProblemKind.Empty, isSubject, "")];

        if (!Parser.TryParse(text, out var template, out var error))
            return [new(MailTextProblemKind.Syntax, isSubject, error)];

        var visitor = new Visitor(isSubject, fields);
        visitor.VisitTemplate(template);
        return visitor.Problems.Concat(isSubject ? [] : Html(text).Concat(Links(text))).Distinct();
    }

    private static IEnumerable<MailTextProblem> Html(string text)
    {
        MarkdownDocument document;
        try
        {
            document = MailMarkdown.Render(text, WithHtml).Document;
        }
        catch (MailTextException exception)
        {
            return [exception.Problem];
        }

        var tags = document.Descendants<HtmlInline>().Select(html => html.Tag)
            .Concat(document.Descendants<HtmlBlock>().Select(html => html.Lines.Lines[0].ToString().Trim()));
        return tags.Take(1).Select(tag => new MailTextProblem(MailTextProblemKind.Html, false, tag));
    }

    private static IEnumerable<MailTextProblem> Links(string text)
    {
        var written = TagParts.Replace(Outputs.Replace(text, Value), "");
        try
        {
            return MailMarkdown.RefusedLinks(MailMarkdown.Render(written, WithHtml).Document)
                .Where(url => !url.StartsWith(Value, StringComparison.Ordinal))
                .Take(1)
                .Select(url => new MailTextProblem(
                    MailTextProblemKind.Link, false, url.Replace(Value, "{{ }}", StringComparison.Ordinal)));
        }
        catch (MailTextException exception)
        {
            return [exception.Problem];
        }
    }

    private static FluidParser CreateParser()
    {
        var parser = new FluidParser();
        foreach (var tag in parser.RegisteredTags.Keys.Where(tag => !Tags.Contains(tag)).ToList())
            parser.RegisteredTags.Remove(tag);

        return parser;
    }

    private sealed class Visitor(
        bool isSubject,
        IReadOnlyList<MailModelField> fields
    ) : AstVisitor
    {
        // The variables of the loops around the current place, the innermost last.
        private readonly List<MailModelField> _items = [];

        private int _loopDepth;

        public List<MailTextProblem> Problems { get; } = [];

        protected override Statement VisitForStatement(ForStatement forStatement)
        {
            if (++_loopDepth > MaxLoopDepth)
                Report(MailTextProblemKind.NotAllowed, $"for ({MaxLoopDepth + 1}x)");

            Visit(forStatement.Source);
            var source = forStatement.Source is MemberExpression member ? Resolve(member, isReporting: false) : null;
            _items.Add(new MailModelField("forloop", "loop"));
            _items.Add(new MailModelField(forStatement.Identifier, "item") { Fields = source?.Fields ?? [] });
            foreach (var statement in forStatement.Statements)
                Visit(statement);

            _loopDepth--;
            _items.RemoveRange(_items.Count - 2, 2);
            foreach (var expression in new[] { forStatement.Limit, forStatement.Offset }.OfType<Expression>())
                Visit(expression);

            if (forStatement.Else is { } otherwise)
                Visit(otherwise);

            return forStatement;
        }

        protected override Expression VisitMemberExpression(MemberExpression memberExpression)
        {
            Resolve(memberExpression, isReporting: true);
            return base.VisitMemberExpression(memberExpression);
        }

        protected override Expression VisitRangeExpression(RangeExpression rangeExpression)
        {
            Report(MailTextProblemKind.NotAllowed, "..");
            return rangeExpression;
        }

        protected override Expression VisitFilterExpression(FilterExpression filterExpression)
        {
            if (!Filters.Contains(filterExpression.Name))
                Report(MailTextProblemKind.NotAllowed, filterExpression.Name);

            return base.VisitFilterExpression(filterExpression);
        }

        // Null: unknown. A field without known members (a value, a dictionary) takes any member.
        private MailModelField? Resolve(MemberExpression member, bool isReporting)
        {
            MailModelField? current = null;
            var path = "";
            foreach (var segment in member.Segments)
            {
                if (segment is not IdentifierSegment { Identifier: var name })
                    continue;

                path = path.Length == 0 ? name : $"{path}.{name}";
                if (current is { Fields.Count: 0 })
                    return null;

                var known = current is null ? _items.AsEnumerable().Reverse().Concat(fields) : current.Fields;
                if (known.FirstOrDefault(field => field.Name == name) is { } found)
                {
                    current = found;
                    continue;
                }

                // Of a list: its length, or an item with the same fields.
                if (current is not null && name is "first" or "last")
                    continue;

                if (isReporting && (current is null || name != "size"))
                    Report(MailTextProblemKind.UnknownField, path);

                return null;
            }

            return current;
        }

        private void Report(MailTextProblemKind kind, string name) => Problems.Add(new(kind, isSubject, name));
    }
}
