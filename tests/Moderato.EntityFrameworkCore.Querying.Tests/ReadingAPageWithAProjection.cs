using Microsoft.EntityFrameworkCore;
using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Querying.Tests;

[Collection(SqlServerTests.Name)]
[Trait("Category", "slow")]
public sealed class ReadingAPageWithAProjection(
    ShopDatabase database
) : IClassFixture<ShopDatabase>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<PagedResult<ProductListItem>> ReadAsync(PageRequest request, int minimumPrice = 0)
    {
        await using var db = database.CreateContext();
        return await db.Products.AsNoTracking()
            .Where(p => p.PriceInCents >= minimumPrice)
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .ToPagedResultAsync(request, p => new ProductListItem(p.Id, p.Name), Cancellation);
    }

    [Fact]
    public async Task Returns_the_requested_page_projected_in_order()
    {
        var page = await ReadAsync(new PageRequest { Page = 2, PageSize = 3 });

        Assert.Equal(["Product 4", "Product 5", "Product 6"], page.Items.Select(p => p.Name));
    }

    [Theory]
    [InlineData(SortDirection.Ascending, "Product 1")]
    [InlineData(SortDirection.Descending, "Product 7")]
    public async Task Orders_by_the_chosen_column_in_the_chosen_direction(SortDirection direction, string first)
    {
        await using var db = database.CreateContext();

        var page = await db.Products.AsNoTracking()
            .OrderBy(p => p.PriceInCents, direction).ThenBy(p => p.Id)
            .ToPagedResultAsync(new PageRequest { PageSize = 1 }, p => new ProductListItem(p.Id, p.Name), Cancellation);

        Assert.Equal(first, Assert.Single(page.Items).Name);
    }

    [Fact]
    public async Task Counts_all_matching_items_not_only_the_page()
    {
        var page = await ReadAsync(new PageRequest { Page = 1, PageSize = 3 }, minimumPrice: 200);

        Assert.Equal((3, 6L, 2), (page.Items.Count, page.TotalItems, page.TotalPages));
    }

    [Fact]
    public async Task Returns_an_empty_page_with_correct_metadata_past_the_last_page()
    {
        var page = await ReadAsync(new PageRequest { Page = 9, PageSize = 3 });

        Assert.Empty(page.Items);
        Assert.Equal((9, 7L, 3), (page.Page, page.TotalItems, page.TotalPages));
    }

    [Fact]
    public async Task Returns_an_empty_page_for_the_largest_page_number()
    {
        var page = await ReadAsync(new PageRequest { Page = int.MaxValue, PageSize = PageRequest.MaxPageSize });

        Assert.Empty(page.Items);
        Assert.Equal(7L, page.TotalItems);
    }
}
