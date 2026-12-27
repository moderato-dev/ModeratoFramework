using Verify = Moderato.Analyzers.Tests.Infrastructure.CodeFixSpec<
    Moderato.Analyzers.Results.ReturnedErrorAnalyzer,
    Moderato.Analyzers.CodeFixes.Results.ReturnedErrorCodeFixProvider>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class ReturningAnError
{
    private const string Errors = """
        public sealed record NameError() : InvalidError("x.name");
        public sealed record LimitError() : RuleViolationError("x.limit");
        public sealed record BlockedError() : RuleViolationError("x.blocked");
        public union RuleError(LimitError, BlockedError);
        public union OpenError(NameError, LimitError, BlockedError, ConcurrencyConflictError);
        public union NestedError(RuleError, NameError);
        public union KindError(RuleViolationError, NameError);

        public static class Operations
        {
            public static Result<int, RuleError> Check() => 1;
            public static Result<NestedError> Nested() => Result.Ok();
            public static Result<ConcurrencyConflictError> Save() => Result.Ok();
        }

        """;

    [Fact]
    public Task Reports_an_error_the_union_does_not_list() => VerifyUnchangedAsync("""
        public static class Handler
        {
            public static Result<int, RuleError> WithValue() => {|MOD0109:new NameError()|};

            public static async Task<Result<RuleError>> WithoutValue()
            {
                await Task.Yield();
                return {|MOD0109:new NameError()|};
            }

            public static Result<LimitError> Single() => {|MOD0109:new NameError()|};

            public static Result<RuleError> Unknown(DomainError error) => {|MOD0109:error|};

            public static Result<RuleError> Branch(bool isLimit) =>
                isLimit ? new LimitError() : {|MOD0109:new NameError()|};

            public static Result<RuleError> Upcast() => (DomainError){|MOD0109:new NameError()|};
        }
        """);

    [Fact]
    public Task Reports_a_failure_whose_errors_the_union_does_not_all_list() => VerifyUnchangedAsync("""
        public static class Handler
        {
            public static Result<RuleError> Saved()
            {
                var saved = Operations.Save();
                return {|MOD0109:saved.Failure|};
            }

            public static Result<int, RuleError> Smaller() => {|MOD0109:Operations.Nested().Failure|};

            public static Result<RuleError> Unknown()
            {
                var failure = Operations.Check().Failure;
                return {|MOD0109:failure|};
            }
        }
        """);

    [Fact]
    public Task Accepts_every_listed_error() => VerifyUnchangedAsync("""
        public static class Handler
        {
            public static Result<int, RuleError> WithValue() => new LimitError();
            public static Result<LimitError> Single() => new LimitError();
            public static Result<NestedError> Nested() => new BlockedError();
            public static Result<KindError> Kind() => new BlockedError();
            public static Result<RuleError> Upcast() => (DomainError)new LimitError();
            public static Result<RuleError> Branch(bool isLimit) => isLimit ? new LimitError() : new BlockedError();
            public static Result<int, RuleError> Ok() => 1;
            public static Result<RuleError> Generic<TError>(TError error) where TError : RuleViolationError =>
                {|MOD0109:error|};
            public static Result<KindError> GenericKind<TError>(TError error) where TError : RuleViolationError => error;

            public static Result<int, OpenError> Widened()
            {
                var opened = Operations.Check();
                if (opened.IsFailure)
                    return opened.Failure;

                var saved = Operations.Save();
                if (saved.IsFailure)
                    return saved.Failure;

                return 1;
            }

            public static Result<OpenError> FromNested() => Operations.Nested().Failure;
            public static Result<string, NestedError> ToNested() => Operations.Check().Failure;
        }
        """);

    [Fact]
    public Task Shortens_a_cast_to_the_union_and_the_Error_of_another_result() => Verify.VerifyAsync(Errors + """
        public static class Handler
        {
            public static async Task<Result<int, RuleError>> Open()
            {
                await Task.Yield();
                // Guard.
                return {|MOD0110:(RuleError)new LimitError()|};
            }

            public static Result<RuleError> Pass()
            {
                var opened = Operations.Check();
                if (opened.IsFailure)
                    return {|MOD0110:opened.Error|};

                var saved = Operations.Save();
                return saved.IsFailure ? {|MOD0110:(RuleError)opened.Error|} : Result.Ok();
            }

            public static Result<OpenError> Widen() => {|MOD0110:(OpenError)Operations.Save().Error|};
        }
        """, Errors + """
        public static class Handler
        {
            public static async Task<Result<int, RuleError>> Open()
            {
                await Task.Yield();
                // Guard.
                return new LimitError();
            }

            public static Result<RuleError> Pass()
            {
                var opened = Operations.Check();
                if (opened.IsFailure)
                    return opened.Failure;

                var saved = Operations.Save();
                return saved.IsFailure ? opened.Failure : Result.Ok();
            }

            public static Result<OpenError> Widen() => Operations.Save().Failure;
        }
        """);

    [Fact]
    public Task Leaves_a_cast_outside_a_result_alone() => VerifyUnchangedAsync("""
        public static class Handler
        {
            public static object Boxed() => (RuleError)new LimitError();
            public static RuleError? Checked(bool isLimit) => isLimit ? (RuleError?)new LimitError() : null;
            public static Result<RuleError> Local(RuleError error) => error;
        }
        """);

    private static Task VerifyUnchangedAsync(string source) => Verify.VerifyAsync(Errors + source, Errors + source);
}
