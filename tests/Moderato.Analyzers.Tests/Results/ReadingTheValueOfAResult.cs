using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.Results.UncheckedResultValueAnalyzer>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class ReadingTheValueOfAResult
{
    private const string Operations = """
        public sealed record NotFoundError() : DomainError("x.not-found");

        public static class Operations
        {
            public static Result<int, NotFoundError> Find() => 1;
            public static bool IsReady() => true;
        }
        """;

    [Fact]
    public Task Without_any_check_is_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            public int Handle()
            {
                var found = Operations.Find();
                return {|MOD0102:found.Value|};
            }
        }
        """);

    [Fact]
    public Task Straight_from_a_call_is_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            public int Handle() => {|MOD0102:Operations.Find().Value|};
        }
        """);

    [Fact]
    public Task After_a_check_of_another_result_is_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            public int Handle()
            {
                var first = Operations.Find();
                var second = Operations.Find();
                if (first.IsFailure) return 0;
                return {|MOD0102:second.Value|};
            }
        }
        """);

    [Fact]
    public Task After_a_check_that_does_not_leave_the_method_is_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            public int Handle()
            {
                var found = Operations.Find();
                if (found.IsFailure) Console.WriteLine("failed");
                return {|MOD0102:found.Value|};
            }
        }
        """);

    [Fact]
    public Task Inside_the_failure_branch_is_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            public int Branch()
            {
                var found = Operations.Find();
                if (found.IsFailure) return {|MOD0102:found.Value|};
                return 0;
            }

            public int Ternary(Result<int, NotFoundError> found) => found.IsSuccess ? 0 : {|MOD0102:found.Value|};
        }
        """);

    [Fact]
    public Task Behind_a_check_combined_with_or_is_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            public int Handle()
            {
                var found = Operations.Find();
                if (found.IsSuccess || Operations.IsReady()) return {|MOD0102:found.Value|};
                return 0;
            }
        }
        """);

    [Fact]
    public Task After_a_guard_clause_is_not_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            public Result<int, NotFoundError> Return()
            {
                var found = Operations.Find();
                if (found.IsFailure) return found.Failure;
                return found.Value + 1;
            }

            public int Throw()
            {
                var found = Operations.Find();
                if (!found.IsSuccess)
                {
                    Console.WriteLine("failed");
                    throw new InvalidOperationException();
                }

                var value = found.Value;
                return value;
            }

            public int InALoop(int count)
            {
                var total = 0;
                for (var i = 0; i < count; i++)
                {
                    var found = Operations.Find();
                    if (found.IsFailure || !Operations.IsReady()) continue;
                    total += found.Value;
                }

                return total;
            }
        }
        """);

    [Fact]
    public Task Inside_a_success_branch_is_not_reported() => Verify.VerifyAsync(Operations + """
        public sealed class Handler
        {
            private readonly Result<int, NotFoundError> _cached = Operations.Find();

            public int If()
            {
                var found = Operations.Find();
                if (found.IsSuccess && Operations.IsReady())
                {
                    return found.Value;
                }

                return 0;
            }

            public int Else()
            {
                var found = Operations.Find();
                if (found.IsFailure) Console.WriteLine("failed");
                else return found.Value;
                return 0;
            }

            public int Ternary(Result<int, NotFoundError> found) => found.IsFailure ? 0 : found.Value;

            public bool And(Result<int, NotFoundError> found) => found.IsSuccess && found.Value > 1;

            public bool Or(Result<int, NotFoundError> found) => found.IsFailure || found.Value > 1;

            public int Pattern(Result<int, NotFoundError> found) => found is { IsSuccess: true } ? found.Value : 0;

            public int Comparison(Result<int, NotFoundError> found) => found.IsFailure == false ? found.Value : 0;

            public int Field() => _cached.IsSuccess ? this._cached.Value : 0;

            public int Match(Result<int, NotFoundError> found) => found.Match(_ => found.Value, _ => 0);

            public IEnumerable<int> Lambda(Result<int, NotFoundError> found)
            {
                if (found.IsFailure) return [];
                return Enumerable.Range(0, 3).Select(i => i + found.Value);
            }

            public string Name(Result<int, NotFoundError> found) => nameof(found.Value);
        }
        """);

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);

    [Fact]
    public Task Is_not_reported_in_test_projects_where_a_failure_throws_and_fails_the_test() =>
        Verify.VerifyAsync(Operations + """
            public sealed class OpeningAnAccount
            {
                private readonly int _value = Operations.Find().Value;
            }
            """,
            "Banking.Domain.Tests");
}
