using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Results.ResultErrorTypeAnalyzer>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class DeclaringTheErrorTypeOfAResult
{
    private const string Errors = """
        public sealed record NameError() : DomainError("x.name");
        public sealed record LimitError() : DomainError("x.limit");
        public union OpenError(NameError, LimitError);
        public union Nested(OpenError, LimitError);
        public sealed record NotAnError(int Code);
        public union Mixed(NotAnError, NameError);
        """;

    [Fact]
    public Task As_a_type_that_is_not_a_domain_error_is_reported() => Verify.VerifyAsync(Errors + """
        public interface IOperations
        {
            Result<int, {|MOD0105:string|}> Parse();
            Result<{|MOD0105:NotAnError|}> Save();
            Task<Result<int, {|MOD0105:Exception|}>> LoadAsync();
        }
        """);

    [Fact]
    public Task As_DomainError_itself_is_reported_because_callers_cannot_know_what_to_handle() =>
        Verify.VerifyAsync(Errors + """
        public interface IOperations
        {
            Result<{|MOD0105:DomainError|}> Save();
        }
        """);

    [Fact]
    public Task As_a_union_with_a_case_that_is_not_a_domain_error_is_reported() => Verify.VerifyAsync(Errors + """
        public interface IOperations
        {
            Result<int, {|MOD0105:Mixed|}> Open();
        }
        """);

    [Fact]
    public Task As_a_domain_error_a_union_of_them_or_a_type_parameter_is_not_reported() =>
        Verify.VerifyAsync(Errors + """
        public interface IOperations
        {
            Result<int, NameError> Name();
            Result<int, OpenError> Open();
            Result<int, Nested> Nested();
            Result<ConcurrencyConflictError> Save();
        }

        public static class Helpers
        {
            public static Result<T, TError> Ok<T, TError>(T value) where T : notnull where TError : notnull => value;
        }
        """);

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);

    [Fact]
    public Task Is_not_reported_in_test_projects_that_exercise_the_generic_primitive() => Verify.VerifyAsync("""
        public sealed class ComparingResults
        {
            public bool Compares() => ((Result<int, int>)Result.Ok(1)).Equals((Result<int, int>)Result.Ok(1));
        }
        """, "Moderato.Results.Tests");
}
