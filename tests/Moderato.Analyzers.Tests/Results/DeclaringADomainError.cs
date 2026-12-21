using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.Results.DomainErrorShapeAnalyzer>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class DeclaringADomainError
{
    [Fact]
    public Task As_an_unsealed_or_abstract_record_is_reported() => Verify.VerifyAsync("""
        public record {|MOD0106:NameError|}() : InvalidError("x.name");
        public abstract record {|MOD0106:CustomerError|} : NotFoundError
        {
            protected CustomerError(string code) : base(code) { }
        }
        public sealed record CustomerNotFoundError() : CustomerError("customers.not-found");
        """);

    [Fact]
    public Task As_a_sealed_record_is_not_reported() => Verify.VerifyAsync("""
        public sealed record NameError(string Reason) : InvalidError("x.name");
        public sealed record Unrelated(string Reason);
        public record OpenUnrelated(string Reason);
        """);

    [Fact]
    public Task Deriving_from_DomainError_without_an_error_kind_is_reported() => Verify.VerifyAsync("""
        public sealed record {|MOD0107:NameError|}(string Reason) : DomainError("x.name");
        """);

    [Fact]
    public Task Deriving_from_each_error_kind_is_not_reported() => Verify.VerifyAsync("""
        public sealed record AccountNotFoundError() : NotFoundError("accounts.not-found");
        public sealed record UnknownBranchError() : InvalidReferenceError("branches.unknown");
        public sealed record AccountClosedError() : StateConflictError("accounts.closed");
        public sealed record MaxAccountsReachedError() : RuleViolationError("accounts.max-reached");
        public sealed record InvalidAmountError() : InvalidError("accounts.amount-invalid");
        public sealed record LockLostError() : ConcurrencyError("accounts.lock-lost");
        """);

    [Fact]
    public Task Without_an_error_kind_in_a_test_project_is_not_reported() => Verify.VerifyAsync("""
        public sealed record NameError(string Reason) : DomainError("x.name");
        """, "Banking.Domain.Tests");

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);
}
