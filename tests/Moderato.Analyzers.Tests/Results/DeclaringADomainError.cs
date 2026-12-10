using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Results.DomainErrorShapeAnalyzer>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class DeclaringADomainError
{
    [Fact]
    public Task As_an_unsealed_or_abstract_record_is_reported() => Verify.VerifyAsync("""
        public record {|MOD0106:NameError|}() : DomainError("x.name");
        public abstract record {|MOD0106:NotFoundError|}(string Code) : DomainError(Code);
        public sealed record CustomerNotFoundError() : NotFoundError("customers.not-found");
        """);

    [Fact]
    public Task As_a_sealed_record_is_not_reported() => Verify.VerifyAsync("""
        public sealed record NameError(string Reason) : DomainError("x.name");
        public sealed record Unrelated(string Reason);
        public record OpenUnrelated(string Reason);
        """);

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);
}
