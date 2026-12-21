using Verify = Moderato.Analyzers.Tests.Infrastructure.CodeFixSpec<
    Moderato.Analyzers.Results.MatchLayoutAnalyzer,
    Moderato.Analyzers.CodeFixes.Results.MatchLayoutCodeFixProvider>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class MatchingAResult
{
    private const string Operations = """
        public sealed record NotFoundError() : DomainError("x.not-found");

        public static class Operations
        {
            public static Result<int, NotFoundError> Find() => 1;
            public static Result<NotFoundError> Save() => Result.Ok();
        }

        """;

    [Fact]
    public Task Names_the_arguments_and_puts_each_on_its_own_line() => Verify.VerifyAsync(Operations + """
        public static class Handler
        {
            public static string Handle() =>
                Operations.Find().{|MOD0108:Match|}(found => found.ToString(), error => error.Code);

            public static string Save()
            {
                var saved = Operations.Save();
                return saved.{|MOD0108:Match|}(() => "ok", failure: error => error.Code);
            }
        }
        """, Operations + """
        public static class Handler
        {
            public static string Handle() =>
                Operations.Find().Match(
                    success: found => found.ToString(),
                    failure: error => error.Code
                );

            public static string Save()
            {
                var saved = Operations.Save();
                return saved.Match(
                    success: () => "ok",
                    failure: error => error.Code
                );
            }
        }
        """);

    [Fact]
    public Task Reports_a_named_call_on_one_line_and_nothing_on_the_layout_or_another_Match() =>
        Verify.VerifyAsync(Operations + """
        public static class Other
        {
            public static int Match(int a, int b) => a + b;
        }

        public static class Handler
        {
            public static string Handle() =>
                Operations.Find().Match(
                    success: found => found.ToString(),
                    failure: error => error.Code
                );

            public static int Sum() => Other.Match(1, 2);

            public static string Save() =>
                Operations.Save().{|MOD0108:Match|}(success: () => "ok", failure: error => error.Code);
        }
        """, Operations + """
        public static class Other
        {
            public static int Match(int a, int b) => a + b;
        }

        public static class Handler
        {
            public static string Handle() =>
                Operations.Find().Match(
                    success: found => found.ToString(),
                    failure: error => error.Code
                );

            public static int Sum() => Other.Match(1, 2);

            public static string Save() =>
                Operations.Save().Match(
                    success: () => "ok",
                    failure: error => error.Code
                );
        }
        """);
}
