using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<
    Moderato.Analyzers.DataAccess.OptionalFilterAnalyzer>;

namespace Moderato.Analyzers.Tests.DataAccess;

public sealed class FilteringOptionally
{
    private const string WhereIf = """
        using System.Linq.Expressions;

        namespace Moderato.EntityFrameworkCore.Querying
        {
            public static class QueryableExtensions
            {
                public static IQueryable<T> WhereIf<T>(this IQueryable<T> source, bool isApplied, Expression<Func<T, bool>> predicate) =>
                    isApplied ? source.Where(predicate) : source;
            }
        }

        """;

    private const string Order = """
        public sealed record Order(long Id, string? Name, int? State);

        """;

    [Fact]
    public async Task A_filter_added_in_an_if_is_reported() => await VerifyAsync("""
        public sealed class OrderReadStore(IQueryable<Order> orders)
        {
            public IQueryable<Order> Find(string? name, int? state)
            {
                var found = orders;
                if (name is { } n)
                    found = found.{|MOD0404:Where|}(o => o.Name == n);

                if (state != null)
                {
                    found = found.{|MOD0404:Where|}(o => o.State == state);
                }

                return found;
            }
        }
        """);

    [Fact]
    public async Task A_filter_in_a_conditional_expression_is_reported() => await VerifyAsync("""
        public sealed class OrderReadStore(IQueryable<Order> orders)
        {
            public IQueryable<Order> Find(string? name) =>
                name is { } n ? orders.{|MOD0404:Where|}(o => o.Name == n) : orders;

            public IQueryable<Order> Other(string? name) =>
                name == null ? orders : orders.{|MOD0404:Where|}(o => o.Name == name);
        }
        """);

    [Fact]
    public async Task A_condition_on_the_request_inside_the_predicate_is_reported() => await VerifyAsync("""
        public sealed class OrderReadStore(IQueryable<Order> orders)
        {
            public IQueryable<Order> Find(string? name, bool isAll) => orders
                .{|MOD0404:Where|}(o => name == null || o.Name == name)
                .{|MOD0404:Where|}(o => o.Id > 0 && (isAll || o.State == 1));
        }
        """);

    [Fact]
    public async Task Filters_that_always_apply_or_differ_per_branch_are_not_reported() => await VerifyAsync("""
        public sealed class OrderReadStore(IQueryable<Order> orders, IQueryable<Order> archive)
        {
            public IQueryable<Order> Find(string name, bool isOpen)
            {
                var found = orders.Where(o => o.State == null || o.Name == name);
                if (isOpen)
                    found = found.Where(o => o.State == 1);
                else
                    found = found.Where(o => o.State == 2);

                return found;
            }

            public IQueryable<Order> Source(string name, bool isArchived) =>
                isArchived ? archive.Where(o => o.Name == name) : orders;

            public IQueryable<Order> Computed(IReadOnlyList<Order> known, bool isKnown)
            {
                var found = orders;
                if (isKnown)
                {
                    var ids = known.Select(o => o.Id).ToList();
                    found = found.Where(o => ids.Contains(o.Id));
                }

                return found;
            }

            public IQueryable<bool> Nested(string? name) =>
                orders.Select(o => archive.Where(a => name == null || a.Name == name).Any());

            public IEnumerable<Order> InMemory(IEnumerable<Order> loaded, string? name) =>
                loaded.Where(o => name == null || o.Name == name);
        }
        """);

    [Fact]
    public Task Without_WhereIf_referenced_nothing_is_reported() => Verify.VerifyAsync(Order + """
        public sealed class OrderReadStore(IQueryable<Order> orders)
        {
            public IQueryable<Order> Find(string? name) => orders.Where(o => name == null || o.Name == name);
        }
        """, "Banking.Infrastructure.Database");

    private static async Task VerifyAsync(string source)
    {
        var spec = await Verify.CreateAsync(Order + source, "Banking.Infrastructure.Database");
        spec.TestState.AdditionalReferences.Add(
            await Infrastructure.Assemblies.CompileAsync(
                "Moderato.EntityFrameworkCore.Querying",
                "using System;\nusing System.Linq;\n" + WhereIf));
        await spec.RunAsync(TestContext.Current.CancellationToken);
    }
}
