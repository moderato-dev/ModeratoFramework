using System.Collections.Immutable;
using System.Text.RegularExpressions;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Messaging;

/// <summary>
/// MOD0601: the <c>static MessageType</c> of an integration event (<c>IIntegrationEvent&lt;TSelf&gt;</c>) is
/// <c>&lt;module&gt;.&lt;kebab-name&gt;.v&lt;n&gt;</c> (ADR-0019), when it is a compile-time constant. The module
/// prefix is checked by <c>m.Publishes&lt;TEvent&gt;()</c> on start: only the registration knows the module.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class MessageTypeNameAnalyzer : DiagnosticAnalyzer
{
    private const string IntegrationEventInterface = "Moderato.Contracts.IIntegrationEvent`1";

    // Same pattern as Moderato.Messaging.MessageTypeName; \z: $ also matches before a trailing newline.
    private static readonly Regex Pattern = new(
        @"^[a-z][a-zA-Z0-9]*(\.[a-z0-9]+(-[a-z0-9]+)*)+\.v[1-9][0-9]*\z",
        RegexOptions.CultureInvariant,
        TimeSpan.FromSeconds(1));

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.MessageTypeName);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterCompilationStartAction(start =>
        {
            var integrationEvent = start.Compilation.GetTypeByMetadataName(IntegrationEventInterface);
            if (integrationEvent is null)
                return;

            start.RegisterSyntaxNodeAction(node => Analyze(node, integrationEvent), SyntaxKind.PropertyDeclaration);
        });
    }

    private static void Analyze(SyntaxNodeAnalysisContext context, INamedTypeSymbol integrationEvent)
    {
        var declaration = (PropertyDeclarationSyntax)context.Node;
        if (declaration.Identifier.ValueText != "MessageType" || !declaration.Modifiers.Any(SyntaxKind.StaticKeyword))
            return;

        if (context.SemanticModel.GetDeclaredSymbol(
            declaration,
            context.CancellationToken) is not { ContainingType: { } type }
            || !ImplementsIntegrationEvent(type, integrationEvent))
        {
            return;
        }

        var value = ValueOf(declaration);
        if (value is null)
            return;

        var constant = context.SemanticModel.GetConstantValue(value, context.CancellationToken);
        if (!constant.HasValue || constant.Value is not string name || Pattern.IsMatch(name))
            return;

        context.ReportDiagnostic(Diagnostic.Create(Descriptors.MessageTypeName, value.GetLocation(), name, type.Name));
    }

    private static bool ImplementsIntegrationEvent(INamedTypeSymbol type, INamedTypeSymbol integrationEvent)
    {
        foreach (var contract in type.AllInterfaces)
        {
            if (SymbolEqualityComparer.Default.Equals(contract.OriginalDefinition, integrationEvent))
                return true;
        }

        return false;
    }

    /// <summary>
    /// The returned expression: <c>=&gt; x</c>, <c>{ get; } = x</c>, <c>get =&gt; x</c> or <c>get { return x; }</c>.
    /// </summary>
    private static ExpressionSyntax? ValueOf(PropertyDeclarationSyntax declaration)
    {
        if (declaration.ExpressionBody is { } body)
            return body.Expression;

        if (declaration.Initializer is { } initializer)
            return initializer.Value;

        var getter = declaration.AccessorList?.Accessors.FirstOrDefault(
            accessor => accessor.IsKind(SyntaxKind.GetAccessorDeclaration));
        if (getter?.ExpressionBody is { } getterBody)
            return getterBody.Expression;

        return getter?.Body is { Statements.Count: 1 } block && block.Statements[
            0] is ReturnStatementSyntax { Expression: { } returned } ? returned : null;
    }
}
