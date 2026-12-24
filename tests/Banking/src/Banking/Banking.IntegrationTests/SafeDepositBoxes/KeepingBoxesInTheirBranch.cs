using Banking.Application.Contracts.Branches;
using Banking.Domain.Customers;
using Banking.Domain.SafeDepositBoxes;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.SafeDepositBoxes;
using Banking.Infrastructure.Database;
using Banking.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Units;
using Moderato.Units.Primitives;

namespace Banking.IntegrationTests.SafeDepositBoxes;

[Trait("Category", "slow")]
public sealed class KeepingBoxesInTheirBranch(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private static UnitId NewId() => UnitId.From(Guid.CreateVersion7());

    // <snippet:in-unit>
    private Task<T> InBranchAsync<T>(UnitId region, UnitId branch, Func<BankingDbContext, Task<T>> work) =>
        api.InTenantAsync(BankingApi.Acme, services =>
        {
            services.GetRequiredService<UnitContextAccessor>()
                .Set(UnitPath.Of<Region>(region).Then<Branch>(branch));
            return work(services.GetRequiredService<BankingDbContext>());
        });
    // </snippet:in-unit>

    private async Task<SafeDepositBoxId> RentAsync(UnitId region, UnitId branch, params UnitId[] otherBranches)
    {
        var customer = Customer.Register(CustomerName.From("Jane Doe"), onlineBankingUserId: null);
        await api.InTenantAsync(BankingApi.Acme, async services =>
        {
            var db = services.GetRequiredService<BankingDbContext>();
            db.Add(new Region { Id = region });
            db.AddRange(otherBranches.Append(branch).Select(id => new Branch { Id = id, ParentId = region }));
            db.Add(customer);
            return await db.SaveChangesAsync(Cancellation);
        });
        var box = SafeDepositBox.Rent(customer.Id, number: 12, api.Time);
        await InBranchAsync(region, branch, db =>
        {
            db.Add(box);
            return db.SaveChangesAsync(Cancellation);
        });
        return box.Id;
    }

    private Task<bool> IsVisibleAsync(UnitId region, UnitId branch, SafeDepositBoxId box) =>
        InBranchAsync(
            region,
            branch,
            db => db.Set<SafeDepositBox>().AnyAsync(stored => stored.Id == box, Cancellation));

    [Fact]
    public async Task A_box_shows_only_in_its_own_branch()
    {
        var (region, ghent, bruges) = (NewId(), NewId(), NewId());

        var box = await RentAsync(region, ghent, bruges);

        Assert.True(await IsVisibleAsync(region, ghent, box));
        Assert.False(await IsVisibleAsync(region, bruges, box));
    }

    [Fact]
    public async Task A_branch_that_moves_to_another_region_takes_its_boxes_along()
    {
        var (flanders, ghent, coast) = (NewId(), NewId(), NewId());
        var box = await RentAsync(flanders, ghent);

        var region = await api.InTenantAsync(BankingApi.Acme, async services =>
        {
            var db = services.GetRequiredService<BankingDbContext>();
            db.Add(new Region { Id = coast });
            await db.SaveChangesAsync(Cancellation);
            return await db.Set<Branch>().Where(branch => branch.Id == ghent)
                .ExecuteUpdateAsync(set => set.SetProperty(branch => branch.ParentId, coast), Cancellation);
        });
        var stored = await InBranchAsync(coast, ghent, db => db.Set<SafeDepositBox>()
            .Where(b => b.Id == box)
            .Select(b => EF.Property<UnitId>(b, "RegionId"))
            .SingleAsync(Cancellation));

        Assert.Equal(1, region);
        Assert.Equal(coast, stored);
    }
}
