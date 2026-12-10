using System.ComponentModel.DataAnnotations;
using Xunit;

namespace Moderato.Contracts.Tests;

public sealed class APageRequest
{
    private sealed record EligibleCustomersQuery : PageRequest
    {
        public bool IsActiveOnly { get; init; }
    }

    private static bool IsValid(PageRequest request) =>
        Validator.TryValidateObject(request, new ValidationContext(request), [], validateAllProperties: true);

    [Fact]
    public void Defaults_to_the_first_page() => Assert.Equal(1, new PageRequest().Page);

    [Fact]
    public void Defaults_to_25_items_per_page() => Assert.Equal(25, new PageRequest().PageSize);

    [Fact]
    public void Allows_at_most_100_items_per_page() => Assert.Equal(100, PageRequest.MaxPageSize);

    [Fact]
    public void Is_valid_by_default() => Assert.True(IsValid(new PageRequest()));

    [Fact]
    public void Is_valid_at_the_maximum_page_size() => Assert.True(IsValid(new PageRequest { PageSize = 100 }));

    [Fact]
    public void Is_invalid_beyond_the_maximum_page_size() => Assert.False(IsValid(new PageRequest { PageSize = 101 }));

    [Fact]
    public void Is_invalid_with_a_page_size_of_zero() => Assert.False(IsValid(new PageRequest { PageSize = 0 }));

    [Fact]
    public void Is_invalid_with_a_page_before_the_first() => Assert.False(IsValid(new PageRequest { Page = 0 }));

    [Fact]
    public void Can_be_extended_with_filters_that_keep_the_paging_rules()
    {
        var query = new EligibleCustomersQuery { IsActiveOnly = true, PageSize = 101 };

        Assert.False(IsValid(query));
        Assert.Equal(1, query.Page);
    }
}
