using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace Moderato.Analyzers.Layout;

/// <summary>
/// MOD0901: a class or struct primary constructor puts each parameter, the <c>)</c> and each base type on its own line.
/// A record only from four parameters.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class PrimaryConstructorLayoutAnalyzer : DiagnosticAnalyzer
{
    private const int MaxRecordParametersOnOneLine = 3;

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics { get; } =
        ImmutableArray.Create(Descriptors.PrimaryConstructorLayout);

    public override void Initialize(AnalysisContext context)
    {
        context.EnableConcurrentExecution();
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.RegisterSyntaxNodeAction(
            Analyze,
            SyntaxKind.ClassDeclaration,
            SyntaxKind.StructDeclaration,
            SyntaxKind.RecordDeclaration,
            SyntaxKind.RecordStructDeclaration);
    }

    public static bool IsLaidOut(TypeDeclarationSyntax type)
    {
        var parameters = type.ParameterList!;
        foreach (var parameter in parameters.Parameters)
        {
            if (!Lines.StartsLine(parameter.GetFirstToken()))
                return false;
        }

        if (parameters.CloseParenToken.IsMissing || !Lines.StartsLine(parameters.CloseParenToken))
            return false;

        if (type.BaseList is not { } baseList)
            return true;

        if (!Lines.OnSameLine(parameters.CloseParenToken, baseList.ColonToken))
            return false;

        var types = baseList.Types;
        for (var i = 0; i < types.Count; i++)
        {
            var startsLine = Lines.StartsLine(types[i].GetFirstToken());
            if (startsLine != (i > 0))
                return false;
        }

        return true;
    }

    private static bool MustBeLaidOut(TypeDeclarationSyntax type)
    {
        var count = type.ParameterList?.Parameters.Count ?? 0;
        return type is RecordDeclarationSyntax ? count > MaxRecordParametersOnOneLine : count > 0;
    }

    private static void Analyze(SyntaxNodeAnalysisContext context)
    {
        var type = (TypeDeclarationSyntax)context.Node;
        if (!MustBeLaidOut(type) || type.ContainsDiagnostics || IsLaidOut(type))
            return;

        context.ReportDiagnostic(
            Diagnostic.Create(
                Descriptors.PrimaryConstructorLayout,
                type.Identifier.GetLocation(),
                type.Identifier.ValueText));
    }
}
