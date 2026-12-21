using Verify = Moderato.Analyzers.Tests.Infrastructure.CodeFixSpec<
    Moderato.Analyzers.Layout.GuardClauseLayoutAnalyzer,
    Moderato.Analyzers.CodeFixes.Layout.GuardClauseLayoutCodeFixProvider>;

namespace Moderato.Analyzers.Tests.Layout;

public sealed class LayingOutAGuardClause
{
    [Fact]
    public Task Adds_a_blank_line_after_a_guard_clause() => Verify.VerifyAsync(
        """
        public static class Seats
        {
            public static int Sell(int? count, IEnumerable<int> seats)
            {
                if (count is null)
                    return 0;
                {|MOD0902:var total = count.Value;|}
                foreach (var seat in seats)
                {
                    if (seat < 0)
                        continue;
                    {|MOD0902:if (seat > 100)
                        throw new InvalidOperationException();|}
                    {|MOD0902:total += seat;|}
                }

                return total;
            }
        }
        """,
        """
        public static class Seats
        {
            public static int Sell(int? count, IEnumerable<int> seats)
            {
                if (count is null)
                    return 0;

                var total = count.Value;
                foreach (var seat in seats)
                {
                    if (seat < 0)
                        continue;

                    if (seat > 100)
                        throw new InvalidOperationException();

                    total += seat;
                }

                return total;
            }
        }
        """);

    [Fact]
    public Task Reports_nothing_after_a_blank_line_a_block_an_if_with_else_or_a_non_jump() => Verify.VerifyAsync(
        """
        public static class Seats
        {
            public static int Sell(int count)
            {
                if (count > 1)
                {
                    return 1;
                }
                var x = count;
                if (x > 2)
                    return 2;
                else
                    x++;
                if (x > 3)
                    x++;
                if (x > 4)
                    return 4;

                throw new InvalidOperationException();
            }
        }
        """,
        """
        public static class Seats
        {
            public static int Sell(int count)
            {
                if (count > 1)
                {
                    return 1;
                }
                var x = count;
                if (x > 2)
                    return 2;
                else
                    x++;
                if (x > 3)
                    x++;
                if (x > 4)
                    return 4;

                throw new InvalidOperationException();
            }
        }
        """);
}
