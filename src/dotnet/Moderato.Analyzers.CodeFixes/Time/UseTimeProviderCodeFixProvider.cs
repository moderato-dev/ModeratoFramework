using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CodeActions;
using Microsoft.CodeAnalysis.CodeFixes;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Moderato.Analyzers.CodeFixes.Time;

/// <summary>
/// MOD0301 fix: replaces the system clock with a <c>TimeProvider</c> in scope (local, parameter, primary constructor
/// parameter, field or property). Only exact equivalents: <c>DateTimeOffset.UtcNow</c> → <c>GetUtcNow()</c>,
/// <c>DateTimeOffset.Now</c> → <c>GetLocalNow()</c>, <c>DateTime.UtcNow</c> → <c>GetUtcNow().UtcDateTime</c>.
/// <c>DateTime.Now</c>/<c>Today</c> have no fix (their <c>Kind</c> would change).
/// </summary>
[ExportCodeFixProvider(LanguageNames.CSharp, Name = nameof(UseTimeProviderCodeFixProvider))]
public sealed class UseTimeProviderCodeFixProvider : CodeFixProvider
{
    private const string EquivalenceKey = "Moderato.UseTimeProvider";

    public override ImmutableArray<string> FixableDiagnosticIds { get; } = ImmutableArray.Create(
        DiagnosticIds.SystemClock);

    public override FixAllProvider GetFixAllProvider() => WellKnownFixAllProviders.BatchFixer;

    public override async Task RegisterCodeFixesAsync(CodeFixContext context)
    {
        var root = await context.Document.GetSyntaxRootAsync(context.CancellationToken).ConfigureAwait(false);
        var model = await context.Document.GetSemanticModelAsync(context.CancellationToken).ConfigureAwait(false);
        if (root is null || model is null)
            return;

        var access = root.FindNode(
            context.Span,
            getInnermostNodeForTie: true).FirstAncestorOrSelf<MemberAccessExpressionSyntax>();
        if (access is null
            || model.GetSymbolInfo(access, context.CancellationToken).Symbol is not IPropertySymbol property
            || Replacement(property) is not { } format
            || FindTimeProvider(model, access, context.CancellationToken) is not { } provider)
        {
            return;
        }

        var replacement = SyntaxFactory.ParseExpression(
            string.Format(System.Globalization.CultureInfo.InvariantCulture, format, provider))
            .WithTriviaFrom(access);
        context.RegisterCodeFix(
            CodeAction.Create(
                $"Use TimeProvider '{provider}'",
                _ => Task.FromResult(context.Document.WithSyntaxRoot(root.ReplaceNode(access, replacement))),
                EquivalenceKey),
            context.Diagnostics);
    }

    private static string? Replacement(IPropertySymbol property) => (property.ContainingType.Name, property.Name) switch
    {
        ("DateTimeOffset", "UtcNow") => "{0}.GetUtcNow()",
        ("DateTimeOffset", "Now") => "{0}.GetLocalNow()",
        ("DateTime", "UtcNow") => "{0}.GetUtcNow().UtcDateTime",
        _ => null,
    };

    private static string? FindTimeProvider(SemanticModel model, SyntaxNode node, CancellationToken cancellationToken)
    {
        var timeProvider = model.Compilation.GetTypeByMetadataName("System.TimeProvider");
        if (timeProvider is null)
            return null;

        var isStaticContext = IsStaticContext(model.GetEnclosingSymbol(node.SpanStart, cancellationToken));
        ISymbol? member = null;
        foreach (var symbol in model.LookupSymbols(node.SpanStart))
        {
            var type = symbol switch
            {
                ILocalSymbol local => local.Type,
                IParameterSymbol parameter => parameter.Type,
                IFieldSymbol field => field.Type,
                IPropertySymbol property => property.Type,
                _ => null,
            };
            if (type is null || !IsTimeProvider(type, timeProvider) || !IsUsable(symbol, isStaticContext))
                continue;

            if (symbol is ILocalSymbol or IParameterSymbol)
                return symbol.Name;

            member ??= symbol;
        }

        return member?.Name;
    }

    private static bool IsTimeProvider(ITypeSymbol type, INamedTypeSymbol timeProvider)
    {
        for (ITypeSymbol? current = type; current is not null; current = current.BaseType)
        {
            if (SymbolEqualityComparer.Default.Equals(current, timeProvider))
                return true;
        }

        return false;
    }

    private static bool IsUsable(ISymbol symbol, bool isStaticContext) => !isStaticContext || symbol switch
    {
        ILocalSymbol => true,
        IParameterSymbol parameter =>
            parameter.ContainingSymbol is IMethodSymbol { MethodKind: not MethodKind.Constructor },
        _ => symbol.IsStatic,
    };

    private static bool IsStaticContext(ISymbol? symbol)
    {
        for (var current = symbol; current is not null; current = current.ContainingSymbol)
        {
            if (current is IMethodSymbol
                {
                    MethodKind: MethodKind.AnonymousFunction
                or MethodKind.LocalFunction
                } function)
            {
                if (function.IsStatic)
                    return true;

                continue;
            }

            return current.IsStatic;
        }

        return false;
    }
}
