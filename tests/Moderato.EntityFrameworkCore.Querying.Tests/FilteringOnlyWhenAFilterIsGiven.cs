using Microsoft.EntityFrameworkCore;
using Moderato.EntityFrameworkCore.Querying.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Querying.Tests;

public sealed class FilteringOnlyWhenAFilterIsGiven
{
    private static readonly IQueryable<int> Numbers = new[] { 1, 2, 3, 4 }.AsQueryable();

    [Fact]
    public void Applies_the_predicate_when_the_condition_is_true() =>
        Assert.Equal([3, 4], Numbers.WhereIf(true, n => n > 2));

    [Fact]
    public void Leaves_the_query_unchanged_when_the_condition_is_false() =>
        Assert.Same(Numbers, Numbers.WhereIf(false, n => n > 2));

    private static string SqlFor(int? minimumPrice)
    {
        using var db = ShopDbContext.Create();
        return db.Products.WhereIf(minimumPrice is not null, p => p.PriceInCents >= minimumPrice).ToQueryString();
    }

    [Fact]
    public void Adds_no_sql_for_a_filter_that_is_not_given() =>
        Assert.DoesNotContain("WHERE", SqlFor(null), StringComparison.Ordinal);

    [Fact]
    public void Adds_the_filter_to_the_sql_when_it_is_given() =>
        Assert.Contains("WHERE", SqlFor(300), StringComparison.Ordinal);

    [Fact]
    public void Rejects_a_missing_predicate() =>
        Assert.Throws<ArgumentNullException>(() => Numbers.WhereIf(true, null!));
}
