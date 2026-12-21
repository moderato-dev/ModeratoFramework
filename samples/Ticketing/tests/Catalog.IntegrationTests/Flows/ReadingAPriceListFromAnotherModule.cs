using Catalog.Application.Contracts.Performances;
using Catalog.Domain.Shared.Performances;
using Catalog.Domain.Shared.Performances.Errors;
using Catalog.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Testing;

namespace Catalog.IntegrationTests.Flows;

/// <summary>
/// <see cref="ICatalogPerformances"/>, the synchronous contract another module (Sales) calls in its own scope.
/// </summary>
[Trait("Category", "slow")]
public sealed class ReadingAPriceListFromAnotherModule(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Another_module_reads_the_state_and_prices_of_a_performance_in_its_tenant()
    {
        using var manager = api.Manager();
        var (_, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());
        await manager.PutOnSaleAsync(performanceId);
        await using var scope = api.TenantScope(CatalogApi.Acme);

        var priceList = (await scope.ServiceProvider.GetRequiredService<ICatalogPerformances>().GetPriceListAsync(
            performanceId,
            Cancellation)).AssertSuccess();

        Assert.Equal((PerformanceState.OnSale, 8), (priceList.State, priceList.Prices.Count));
        Assert.Contains(new PerformancePrice("Balcony", TicketType.Student, 1800), priceList.Prices);
    }

    [Fact]
    public async Task Another_tenants_performance_is_not_found()
    {
        using var manager = api.Manager(CatalogApi.Acme);
        var (_, performanceId) = await manager.ReadyToSellAsync(api.Time.GetUtcNow());
        await using var scope = api.TenantScope(CatalogApi.Globex);

        var result = await scope.ServiceProvider.GetRequiredService<ICatalogPerformances>().GetPriceListAsync(
            performanceId,
            Cancellation);

        Assert.Equal(performanceId, result.AssertFailure().Is<PerformanceErrors.NotFound>().PerformanceId);
    }
}
