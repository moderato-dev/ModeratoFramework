using Microsoft.CodeAnalysis.Testing;
using Moderato.Analyzers.Results;
using Moderato.Analyzers.Tests.Infrastructure;

namespace Moderato.Analyzers.Tests.Results;

public sealed class DeclaringAUnion
{
    private const string Errors = """
        public sealed record NameError() : DomainError("x.name");
        public sealed record LimitError() : DomainError("x.limit");
        public sealed record BlockedError() : DomainError("x.blocked");
        """;

    [Fact]
    public Task Suppresses_value_type_equality_on_the_union() => VerifyAsync(
        Errors + """
            public union {|#0:RuleError|}(LimitError, BlockedError);
            """,
        Suppressed("CA1815", 0));

    [Fact]
    public Task Suppresses_the_named_alternate_of_a_widening_operator_in_the_union() => VerifyAsync(
        Errors + """
            public union {|#0:RuleError|}(LimitError, BlockedError);

            public union {|#1:OpenError|}(NameError, LimitError, BlockedError)
            {
                public static implicit operator {|#2:OpenError|}(RuleError error) => error switch
                {
                    LimitError e => e,
                    BlockedError e => e,
                };
            }
            """,
        Suppressed("CA1815", 0),
        Suppressed("CA1815", 1),
        Suppressed("CA2225", 2));

    [Fact]
    public Task Keeps_both_rules_on_an_ordinary_struct() => VerifyAsync(
        """
        public readonly struct {|#0:Money|}
        {
            public decimal Amount { get; init; }
            public static implicit operator {|#1:Money|}(decimal amount) => new() { Amount = amount };
        }
        """,
        Reported("CA1815", 0),
        Reported("CA2225", 1));

    private static DiagnosticResult Reported(string id, int location) =>
        new DiagnosticResult(id, Microsoft.CodeAnalysis.DiagnosticSeverity.Warning).WithLocation(location);

    private static DiagnosticResult Suppressed(string id, int location) =>
        Reported(id, location).WithIsSuppressed(true);

    private static async Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        var spec = await AnalyzerSpec<UnionDiagnosticSuppressor>.CreateAsync(source);
        spec.ExpectedDiagnostics.AddRange(expected);
        spec.TestBehaviors |= TestBehaviors.SkipSuppressionCheck;
        await spec.RunWithAsync(new NetAnalyzersStandIn(), TestContext.Current.CancellationToken);
    }
}
