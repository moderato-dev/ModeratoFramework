using Microsoft.CodeAnalysis.Testing;
using Moderato.Analyzers.Results;
using Moderato.Analyzers.Tests.Infrastructure;

namespace Moderato.Analyzers.Tests.Results;

/// <summary>
/// CA1508 (dead conditional code) against union code (#32), with the real .NET analyzer and the union suppressor: its
/// flow analysis calls every arm of an inline union-to-union switch "always true" after <c>is { } x</c> on a nullable
/// union. The widening operator (ADR-0018) keeps the switch out of that flow, so it is the guidance, not a suppression.
/// </summary>
public sealed class WideningAUnion
{
    private const string Errors = """
        public sealed record NameError() : DomainError("x.name");
        public sealed record LimitError() : DomainError("x.limit");
        public sealed record BlockedError() : DomainError("x.blocked");
        public union RuleError(LimitError, BlockedError);
        """;

    [Fact]
    public Task Inline_after_a_nullable_pattern_trips_CA1508_on_every_arm() => VerifyAsync(
        Errors + """
            public union OpenError(NameError, LimitError, BlockedError);

            public static class Handler
            {
                public static OpenError? Widen(RuleError? rule)
                {
                    if (rule is { } broken)
                    {
                        return broken switch
                        {
                            {|#0:LimitError e => (OpenError)e|},
                            {|#1:BlockedError e => (OpenError)e|},
                        };
                    }

                    return null;
                }
            }
            """,
        AlwaysTrue(0),
        AlwaysTrue(1));

    [Fact]
    public Task With_the_widening_operator_after_a_nullable_pattern_is_clean() => VerifyAsync(
        Errors + """
            public union OpenError(NameError, LimitError, BlockedError)
            {
                public static implicit operator OpenError(RuleError error) => error switch
                {
                    LimitError e => e,
                    BlockedError e => e,
                };
            }

            public static class Handler
            {
                public static OpenError? Widen(RuleError? rule)
                {
                    if (rule is { } broken)
                        return broken;

                    return null;
                }
            }
            """);

    [Fact]
    public Task Still_reports_a_genuinely_dead_condition() => VerifyAsync(
        """
        public static class Handler
        {
            public static int Count(string name)
            {
                if (name is null)
                    return 0;

                return {|#0:name is null|} ? 0 : name.Length;
            }
        }
        """,
        new DiagnosticResult("CA1508", Microsoft.CodeAnalysis.DiagnosticSeverity.Warning).WithLocation(0));

    private static DiagnosticResult AlwaysTrue(int location) =>
        new DiagnosticResult("CA1508", Microsoft.CodeAnalysis.DiagnosticSeverity.Warning).WithLocation(location);

    private static async Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        var spec = await AnalyzerSpec<UnionDiagnosticSuppressor>.CreateAsync(source);
        spec.TestState.AnalyzerConfigFiles.Add(("/.globalconfig", """
            is_global = true
            dotnet_diagnostic.CA1508.severity = warning
            """));
        spec.ExpectedDiagnostics.AddRange(expected);
        spec.TestBehaviors |= TestBehaviors.SkipSuppressionCheck;
        await spec.RunWithAsync(NetAnalyzers.For("CA1508"), TestContext.Current.CancellationToken);
    }
}
