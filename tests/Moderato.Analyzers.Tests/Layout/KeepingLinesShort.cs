using Microsoft.CodeAnalysis.Testing;
using Moderato.Analyzers.Tests.Infrastructure;
using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Layout.LineLengthAnalyzer>;

namespace Moderato.Analyzers.Tests.Layout;

public sealed class KeepingLinesShort
{
    private static readonly string LongName = new('x', 110);

    [Fact]
    public Task Reports_the_part_of_a_code_line_or_a_comment_past_120_columns() => Verify.VerifyAsync(
        $$"""
        public static class Seats
        {
            // {{LongName}} 1234
            public static int {{LongName}}() => 1;
            public static int Short() => 1;
        }
        """,
        Past(3, 121, 123),
        Past(4, 121, 141));

    [Fact]
    public Task Reports_nothing_on_a_line_of_exactly_120_columns() => Verify.VerifyAsync(
        $$"""
        public static class Seats
        {
            // {{new string('x', 113)}}
        }
        """);

    [Fact]
    public async Task Takes_the_maximum_from_max_line_length_in_the_editorconfig()
    {
        var spec = await Verify.CreateAsync(
            """
            public static class Seats
            {
                public static int Count() => 1;
            }
            """);
        spec.TestState.AnalyzerConfigFiles.Add(("/.editorconfig", "root = true\n[*.cs]\nmax_line_length = 34\n"));
        spec.ExpectedDiagnostics.Add(Past(3, 35, 36, maximum: 34));

        await spec.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task Reports_nothing_when_max_line_length_is_off()
    {
        var spec = await Verify.CreateAsync(
            $$"""
            public static class Seats
            {
                public static int {{LongName}}() => 1;
            }
            """);
        spec.TestState.AnalyzerConfigFiles.Add(("/.editorconfig", "root = true\n[*.cs]\nmax_line_length = off\n"));

        await spec.RunAsync(TestContext.Current.CancellationToken);
    }

    [Fact]
    public Task Reports_nothing_inside_a_multi_line_string_but_does_on_the_line_it_starts() => Verify.VerifyAsync(
        $$""""
        public static class Seats
        {
            public const string Json = """
                {"{{LongName}}": 1}
                """;
            public static string Sql(string name) => $"""
                {name} {{LongName}}
                """;
            public const string Text = """{{LongName}}""";
        }
        """",
        Past(9, 121, 149));

    private static DiagnosticResult Past(int line, int column, int endColumn, int maximum = 120) =>
        TestSetup.Diagnostic("MOD0903")
            .WithSpan(line, column, line, endColumn)
            .WithArguments(endColumn - 1, maximum);
}
