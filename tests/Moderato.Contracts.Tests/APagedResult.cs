using System.Text.Json;
using Xunit;

namespace Moderato.Contracts.Tests;

public sealed class APagedResult
{
    [Fact]
    public void Carries_the_items_of_the_requested_page()
    {
        var result = PagedResult.Create<string>(["a", "b"], page: 2, pageSize: 2, totalItems: 5);

        Assert.Equal(["a", "b"], result.Items);
        Assert.Equal(2, result.Page);
        Assert.Equal(2, result.PageSize);
        Assert.Equal(5, result.TotalItems);
    }

    [Theory]
    [InlineData(0, 25, 0)]
    [InlineData(1, 25, 1)]
    [InlineData(25, 25, 1)]
    [InlineData(26, 25, 2)]
    [InlineData(101, 100, 2)]
    public void Computes_the_total_pages_rounding_up(long totalItems, int pageSize, int expectedPages) =>
        Assert.Equal(expectedPages, PagedResult.Create<int>([], 1, pageSize, totalItems).TotalPages);

    [Fact]
    public void Gives_an_empty_list_with_correct_metadata_for_a_page_out_of_range()
    {
        var result = PagedResult.Create<string>([], page: 9, pageSize: 10, totalItems: 25);

        Assert.Empty(result.Items);
        Assert.Equal(9, result.Page);
        Assert.Equal(25, result.TotalItems);
        Assert.Equal(3, result.TotalPages);
    }

    [Fact]
    public void Takes_page_and_page_size_from_the_request()
    {
        var result = PagedResult.Create<string>(["a"], new PageRequest { Page = 3, PageSize = 1 }, totalItems: 3);

        Assert.Equal(3, result.Page);
        Assert.Equal(1, result.PageSize);
        Assert.Equal(3, result.TotalPages);
    }

    [Fact]
    public void Survives_a_JSON_round_trip()
    {
        var page = PagedResult.Create<string>(["a"], page: 2, pageSize: 1, totalItems: 3);

        var copy = JsonSerializer.Deserialize<PagedResult<string>>(JsonSerializer.Serialize(page));

        Assert.NotNull(copy);
        Assert.Equal(["a"], copy.Items);
        Assert.Equal(3, copy.TotalPages);
    }
}
