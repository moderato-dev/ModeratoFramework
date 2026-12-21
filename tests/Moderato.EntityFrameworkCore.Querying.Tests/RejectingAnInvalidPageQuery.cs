using Moderato.Contracts;
using Moderato.EntityFrameworkCore.Querying.Tests.Fixtures;

namespace Moderato.EntityFrameworkCore.Querying.Tests;

public sealed class RejectingAnInvalidPageQuery
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Rejects_a_missing_request()
    {
        await using var db = ShopDbContext.Create();

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            db.Products.OrderBy(p => p.Id).ToPagedResultAsync(null!, p => p.Name, Cancellation));
    }

    [Fact]
    public async Task Rejects_a_missing_projection()
    {
        await using var db = ShopDbContext.Create();

        await Assert.ThrowsAsync<ArgumentNullException>(() =>
            db.Products.OrderBy(p => p.Id).ToPagedResultAsync<ProductRow, string>(
                new PageRequest(),
                null!,
                Cancellation));
    }
}
