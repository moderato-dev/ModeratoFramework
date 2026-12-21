using Microsoft.CodeAnalysis.Testing;
using Moderato.Analyzers.Results;
using Moderato.Analyzers.Tests.Infrastructure;

namespace Moderato.Analyzers.Tests.Results;

public sealed class BundlingErrorsPerAggregate
{
    [Fact]
    public Task Suppresses_nested_visible_types_on_a_domain_error_in_a_static_errors_class() => VerifyAsync(
        """
        public static class AccountErrors
        {
            public sealed record {|#0:NotFound|}(long AccountId) : NotFoundError("accounts.not-found");
            public sealed record {|#1:Closed|}(long AccountId) : StateConflictError("accounts.closed");
        }
        """,
        Suppressed(0),
        Suppressed(1));

    [Fact]
    public Task Keeps_the_rule_on_a_nested_type_that_is_no_domain_error() => VerifyAsync(
        """
        public static class AccountErrors
        {
            public sealed record {|#0:Details|}(long AccountId);
        }
        """,
        Reported(0));

    [Fact]
    public Task Keeps_the_rule_on_a_domain_error_nested_in_another_class() => VerifyAsync(
        """
        public static class BankingPermissions
        {
            public sealed record {|#0:NotFound|}() : NotFoundError("accounts.not-found");
        }

        public sealed class AccountErrors
        {
            public sealed record {|#1:Closed|}() : StateConflictError("accounts.closed");
        }
        """,
        Reported(0),
        Reported(1));

    private static DiagnosticResult Reported(int location) =>
        new DiagnosticResult("CA1034", Microsoft.CodeAnalysis.DiagnosticSeverity.Warning).WithLocation(location);

    private static DiagnosticResult Suppressed(int location) => Reported(location).WithIsSuppressed(true);

    private static async Task VerifyAsync(string source, params DiagnosticResult[] expected)
    {
        var spec = await AnalyzerSpec<NestedErrorSuppressor>.CreateAsync(source);
        spec.ExpectedDiagnostics.AddRange(expected);
        spec.TestBehaviors |= TestBehaviors.SkipSuppressionCheck;
        await spec.RunWithAsync(new NetAnalyzersStandIn(), TestContext.Current.CancellationToken);
    }
}
