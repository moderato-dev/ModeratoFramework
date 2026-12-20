using Verify = Moderato.Analyzers.Tests.Infrastructure.AnalyzerSpec<Moderato.Analyzers.DataAccess.ManualPagingAnalyzer>;

namespace Moderato.Analyzers.Tests.DataAccess;

public sealed class PagingByHand
{
    private const string Model = """
        namespace Moderato.Contracts
        {
            public record PageRequest { public int Page { get; init; } = 1; public int PageSize { get; init; } = 25; }
            public sealed record PagedResult<T>(IReadOnlyList<T> Items, int Page, int PageSize, long TotalItems);
        }

        public sealed record Order(long Id, string Name);

        """;

    [Fact]
    public Task Skip_on_a_query_in_a_method_returning_a_page_is_reported() => Verify.VerifyAsync(Model + """
        public sealed class OrderReadStore(IQueryable<Order> orders)
        {
            public Task<Moderato.Contracts.PagedResult<string>> FindAsync(Moderato.Contracts.PageRequest query)
            {
                var total = orders.LongCount();
                var items = orders.OrderBy(o => o.Id).{|MOD0402:Skip|}((query.Page - 1) * query.PageSize).Take(query.PageSize).Select(o => o.Name).ToList();
                return Task.FromResult(new Moderato.Contracts.PagedResult<string>(items, query.Page, query.PageSize, total));
            }

            public Moderato.Contracts.PagedResult<string>? Find(Moderato.Contracts.PageRequest query) =>
                new([.. orders.{|MOD0402:Skip|}(query.PageSize).Select(o => o.Name)], query.Page, query.PageSize, 0);
        }
        """, "Banking.Infrastructure.Database");

    [Fact]
    public Task Skip_elsewhere_is_not_reported() => Verify.VerifyAsync(Model + """
        public sealed class OrderReadStore(IQueryable<Order> orders)
        {
            public List<Order> Rest(int count) => [.. orders.Skip(count)];

            public Moderato.Contracts.PagedResult<string> Page(IEnumerable<string> names, Moderato.Contracts.PageRequest query) =>
                new([.. names.Skip(query.PageSize)], query.Page, query.PageSize, 0);
        }
        """, "Banking.Infrastructure.Database");
}
