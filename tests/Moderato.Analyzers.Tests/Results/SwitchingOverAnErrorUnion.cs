using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.Results.ErrorUnionSwitchAnalyzer>;

namespace Moderato.Analyzers.Tests.Results;

public sealed class SwitchingOverAnErrorUnion
{
    private const string Errors = """
        public sealed record NameError() : DomainError("x.name");
        public sealed record LimitError(int Maximum) : DomainError("x.limit");
        public sealed record BlockedError() : DomainError("x.blocked");
        public union OpenError(NameError, LimitError, BlockedError);
        public sealed record NotAnError(int Code);
        public union Mixed(NotAnError, NameError);
        """;

    [Fact]
    public Task With_a_discard_arm_is_reported() => Verify.VerifyAsync(Errors + """
        public static class Map
        {
            public static int Status(OpenError error) => error switch
            {
                NameError => 400,
                {|MOD0103:_|} => 422,
            };
        }
        """);

    [Fact]
    public Task With_a_var_arm_is_reported() => Verify.VerifyAsync(Errors + """
        public static class Map
        {
            public static int Status(OpenError error) => error switch
            {
                NameError => 400,
                {|MOD0103:var other|} => 422,
            };
        }
        """);

    [Fact]
    public Task With_a_DomainError_arm_is_reported_because_it_hides_new_cases() => Verify.VerifyAsync(Errors + """
        public static class Map
        {
            public static int Status(OpenError error) => error switch
            {
                NameError => 400,
                {|MOD0103:DomainError e|} => 422,
            };
        }
        """);

    [Fact]
    public Task With_an_empty_property_or_negated_arm_is_reported() => Verify.VerifyAsync(Errors + """
        public static class Map
        {
            public static int Status(OpenError error) => error switch
            {
                NameError => 400,
                {|MOD0103:not LimitError|} => 409,
                {|MOD0103:{ }|} => 422,
            };
        }
        """);

    [Fact]
    public Task As_a_switch_statement_is_reported() => Verify.VerifyAsync(Errors + """
        public static class Map
        {
            public static int Status(OpenError error)
            {
                {|MOD0104:switch|} (error)
                {
                    case NameError: return 400;
                    default: return 422;
                }
            }
        }
        """);

    [Fact]
    public Task With_one_arm_per_case_is_not_reported() => Verify.VerifyAsync(Errors + """
        public static class Map
        {
            public static int Status(OpenError error) => error switch
            {
                NameError => 400,
                LimitError { Maximum: > 5 } => 409,
                LimitError e => 422,
                BlockedError or NameError => 423,
            };
        }
        """);

    [Fact]
    public Task Over_a_union_that_is_not_all_domain_errors_or_over_DomainError_is_not_reported() => Verify.VerifyAsync(Errors + """
        public static class Map
        {
            public static int Mixed(Mixed value) => value switch
            {
                NameError => 1,
                _ => 2,
            };

            public static int Any(DomainError error)
            {
                switch (error)
                {
                    case NameError: return 1;
                    default: return 2;
                }
            }
        }
        """);

    [Fact]
    public Task Is_not_reported_in_the_documented_Banking_sample() =>
        Verify.VerifyAsync(BankingSample.All);
}
