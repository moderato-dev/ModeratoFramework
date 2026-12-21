using Microsoft.CodeAnalysis;

namespace Moderato.StronglyTypedValues.Generators.Tests;

public sealed class ReportingMisuse
{
    [Fact]
    public void Valid_id_reports_nothing()
    {
        var run = GeneratorHarness.Run("""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value);
            """);

        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Fact]
    public void MODID001_id_that_is_not_partial()
    {
        var run = GeneratorHarness.Run("""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly record struct CustomerId(long Value);
            """);

        AssertSingle(run, "MODID001", "CustomerId");
    }

    [Theory]
    [InlineData("public partial record struct CustomerId(long Value);")]
    [InlineData("public readonly partial struct CustomerId { public long Value { get; } }")]
    public void MODID002_id_that_is_not_a_readonly_record_struct(string declaration)
    {
        var run = GeneratorHarness.Run($"""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            {declaration}
            """);

        Assert.Contains(run.GeneratorDiagnostics, diagnostic => diagnostic.Id == "MODID002");
        Assert.Empty(run.HintNames);
    }

    [Theory]
    [InlineData("decimal")]
    [InlineData("long?")]
    [InlineData("string?")]
    [InlineData("System.DateTimeOffset")]
    public void MODID003_id_with_an_unsupported_underlying_type(string valueType)
    {
        var run = GeneratorHarness.Run($"""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId({valueType} Value);
            """);

        AssertSingle(run, "MODID003", "CustomerId");
    }

    [Theory]
    [InlineData("(long Value, long Branch);")]
    [InlineData("(long Number);")]
    [InlineData("(long Value) { public string Label { get; init; } = \"\"; }")]
    [InlineData("(long Value) { private readonly int _extra; }")]
    [InlineData("{ public long Value { get; init; } }")]
    public void MODID004_id_without_exactly_one_property_named_Value(string shape)
    {
        var run = GeneratorHarness.Run($"""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId{shape}
            """);

        AssertSingle(run, "MODID004", "CustomerId");
    }

    [Fact]
    public void Static_members_do_not_count_as_properties()
    {
        var run = GeneratorHarness.Run("""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly partial record struct CustomerId(long Value)
            {
                public static CustomerId First { get; } = new(1);
                private const long Seed = 1;
            }
            """);

        Assert.Empty(run.GeneratorDiagnostics);
    }

    [Theory]
    [InlineData(
        "public static partial class Outer { [Moderato.StronglyTypedValues.StronglyTypedId] public readonly partial "
        + "record struct CustomerId(long Value); }")]
    [InlineData(
        "[Moderato.StronglyTypedValues.StronglyTypedId] public readonly partial record struct CustomerId<T>(long "
        + "Value);")]
    [InlineData(
        "[Moderato.StronglyTypedValues.StronglyTypedId] file readonly partial record struct CustomerId(long Value);")]
    public void MODID005_id_that_is_nested_generic_or_file_local(string declaration)
    {
        var run = GeneratorHarness.Run(declaration);

        AssertSingle(run, "MODID005", "CustomerId");
    }

    [Theory]
    [InlineData("")]
    [InlineData("((Moderato.StronglyTypedValues.GuidKind)42)")]
    public void MODID006_guid_id_without_a_valid_guid_kind(string arguments)
    {
        var run = GeneratorHarness.Run($"""
            [Moderato.StronglyTypedValues.StronglyTypedId{arguments}]
            public readonly partial record struct AccountId(System.Guid Value);
            """);

        AssertSingle(run, "MODID006", "AccountId");
    }

    [Theory]
    [InlineData("long")]
    [InlineData("string")]
    public void MODID007_guid_kind_on_an_id_that_does_not_wrap_a_guid(string valueType)
    {
        var run = GeneratorHarness.Run($"""
            [Moderato.StronglyTypedValues.StronglyTypedId(Moderato.StronglyTypedValues.GuidKind.V7)]
            public readonly partial record struct CustomerId({valueType} Value);
            """);

        AssertSingle(run, "MODID007", "CustomerId");
    }

    [Fact]
    public void Diagnostic_points_at_the_id_name()
    {
        var run = GeneratorHarness.Run("""
            [Moderato.StronglyTypedValues.StronglyTypedId]
            public readonly record struct CustomerId(long Value);
            """);

        var diagnostic = Assert.Single(run.GeneratorDiagnostics);
        var span = diagnostic.Location.GetLineSpan();
        Assert.Equal("Source0.cs", span.Path);
        Assert.Equal(1, span.StartLinePosition.Line);
        Assert.Equal(
            "CustomerId",
            run.Compilation.SyntaxTrees.First().GetText(TestContext.Current.CancellationToken).ToString(
                diagnostic.Location.SourceSpan));
    }

    private static void AssertSingle(GeneratorRun run, string id, string typeName)
    {
        var diagnostic = Assert.Single(run.GeneratorDiagnostics);
        Assert.Equal(id, diagnostic.Id);
        Assert.Equal(DiagnosticSeverity.Error, diagnostic.Severity);
        Assert.Contains(
            typeName,
            diagnostic.GetMessage(System.Globalization.CultureInfo.InvariantCulture),
            StringComparison.Ordinal);
        Assert.Empty(run.HintNames);
    }
}
