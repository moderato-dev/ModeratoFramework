using Verify = Moderato.Analyzers.Tests.Infrastructure.CodeFixSpec<
    Moderato.Analyzers.Layout.PrimaryConstructorLayoutAnalyzer,
    Moderato.Analyzers.CodeFixes.Layout.PrimaryConstructorLayoutCodeFixProvider>;

namespace Moderato.Analyzers.Tests.Layout;

public sealed class LayingOutAPrimaryConstructor
{
    [Fact]
    public Task Puts_each_parameter_and_the_closing_parenthesis_on_its_own_line() => Verify.VerifyAsync(
        """
        public sealed class {|MOD0901:Handler|}(TimeProvider time, string name)
        {
        }
        """,
        """
        public sealed class Handler(
            TimeProvider time,
            string name
        )
        {
        }
        """);

    [Fact]
    public Task Puts_the_base_types_after_the_closing_parenthesis_one_per_line() => Verify.VerifyAsync(
        """
        public interface IFirst;
        public interface ISecond;

        public sealed class {|MOD0901:Handler|}(
            TimeProvider time) : IFirst, ISecond
        {
        }
        """,
        """
        public interface IFirst;
        public interface ISecond;

        public sealed class Handler(
            TimeProvider time
        ) : IFirst,
            ISecond
        {
        }
        """);

    [Fact]
    public Task Lays_out_a_single_parameter_and_a_nested_struct_the_same_way() => Verify.VerifyAsync(
        """
        public static class Outer
        {
            public readonly struct {|MOD0901:Window|}(DateTimeOffset start) : IEquatable<int>
            {
                public bool Equals(int other) => false;
            }
        }
        """,
        """
        public static class Outer
        {
            public readonly struct Window(
                DateTimeOffset start
            ) : IEquatable<int>
            {
                public bool Equals(int other) => false;
            }
        }
        """);

    [Fact]
    public Task Reports_nothing_on_the_layout_records_and_types_without_parameters() => Verify.VerifyAsync(
        """
        public interface IFirst;
        public interface ISecond;
        public abstract class Base(
            string name
        );

        public sealed class Handler(
            TimeProvider time,
            [System.ComponentModel.Description("x")] string name = "n"
        ) : Base(name),
            IFirst,
            ISecond;

        public sealed class Empty();
        public sealed class None : IFirst;
        public sealed record Placed(Guid OrderId, string Name) : IFirst;
        """,
        """
        public interface IFirst;
        public interface ISecond;
        public abstract class Base(
            string name
        );

        public sealed class Handler(
            TimeProvider time,
            [System.ComponentModel.Description("x")] string name = "n"
        ) : Base(name),
            IFirst,
            ISecond;

        public sealed class Empty();
        public sealed class None : IFirst;
        public sealed record Placed(Guid OrderId, string Name) : IFirst;
        """);
}
