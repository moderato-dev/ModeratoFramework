using Banking.Application.Contracts.SafeDepositBoxes.Responses;
using Banking.Application.SafeDepositBoxes;
using Banking.Domain.Customers;
using Banking.Domain.SafeDepositBoxes;
using Banking.Domain.Shared.Branches;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.SafeDepositBoxes;
using Banking.Infrastructure.Database;
using Banking.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.IntegrationTests.SafeDepositBoxes;

[Trait("Category", "slow")]
public sealed class KeepingBoxesInTheirBranch(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private Region NewRegion() => TestBranches.Region(api.Time);

    private Branch NewBranch(Region region) => TestBranches.Branch(region, api.Time);

    // <snippet:in-unit>
    private Task<T> InBranchAsync<T>(UnitId region, UnitId branch, Func<BankingDbContext, Task<T>> work) =>
        api.InTenantAsync(BankingApi.Acme, services =>
        {
            services.GetRequiredService<UnitContextAccessor>()
                .Set(UnitPath.Of<Region>(region).Then<Branch>(branch));
            return work(services.GetRequiredService<BankingDbContext>());
        });
    // </snippet:in-unit>

    private async Task<SafeDepositBoxId> RentAsync(Region region, Branch branch, params Branch[] otherBranches)
    {
        var customer = Customer.Register(CustomerName.From("Jane Doe"), onlineBankingUserId: null);
        await api.InTenantAsync(BankingApi.Acme, async services =>
        {
            var db = services.GetRequiredService<BankingDbContext>();
            db.Add(region);
            db.AddRange(otherBranches.Append(branch));
            db.Add(customer);
            return await db.SaveChangesAsync(Cancellation);
        });
        var box = SafeDepositBox.Rent(customer.Id, number: 12, api.Time);
        await InBranchAsync(region.Id, branch.Id, db =>
        {
            db.Add(box);
            return db.SaveChangesAsync(Cancellation);
        });
        return box.Id;
    }

    private Task<PagedResult<BoxListItem>> InRegionAsync(UnitId region, Func<UnitTree, VisibleUnits> access) =>
        api.InTenantAsync(BankingApi.Acme, async services =>
        {
            services.GetRequiredService<UnitContextAccessor>().Set(UnitPath.Of<Region>(region));
            var tree = await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation);
            return await new BoxesInRegionHandler(
                    new FixedAccess(access(tree)),
                    services.GetRequiredService<IBoxesInRegionReadStore>())
                .HandleAsync(new BoxesInRegionQuery(new PageRequest()), Cancellation);
        });

    private Task<bool> IsVisibleAsync(UnitId region, UnitId branch, SafeDepositBoxId box) =>
        InBranchAsync(
            region,
            branch,
            db => db.Set<SafeDepositBox>().AnyAsync(stored => stored.Id == box, Cancellation));

    [Fact]
    public async Task A_box_shows_only_in_its_own_branch()
    {
        var region = NewRegion();
        var (ghent, bruges) = (NewBranch(region), NewBranch(region));

        var box = await RentAsync(region, ghent, bruges);

        Assert.True(await IsVisibleAsync(region.Id, ghent.Id, box));
        Assert.False(await IsVisibleAsync(region.Id, bruges.Id, box));
    }

    [Fact]
    public async Task A_branch_that_moves_to_another_region_takes_its_boxes_along()
    {
        var (flanders, coast) = (NewRegion(), NewRegion());
        var ghent = NewBranch(flanders);
        var box = await RentAsync(flanders, ghent);

        var region = await api.InTenantAsync(BankingApi.Acme, async services =>
        {
            var db = services.GetRequiredService<BankingDbContext>();
            db.Add(coast);
            await db.SaveChangesAsync(Cancellation);
            return await db.Set<Branch>().Where(branch => branch.Id == ghent.Id)
                .ExecuteUpdateAsync(set => set.SetProperty(branch => branch.ParentId, coast.Id), Cancellation);
        });
        var stored = await InBranchAsync(coast.Id, ghent.Id, db => db.Set<SafeDepositBox>()
            .Where(b => b.Id == box)
            .Select(b => EF.Property<UnitId>(b, "RegionId"))
            .SingleAsync(Cancellation));

        Assert.Equal(1, region);
        Assert.Equal(coast.Id, stored);
    }

    [Fact]
    public async Task A_list_over_a_region_shows_the_branches_the_user_may_see()
    {
        var (region, elsewhere) = (NewRegion(), NewRegion());
        var (ghent, bruges) = (NewBranch(region), NewBranch(region));
        var box = await RentAsync(region, ghent, bruges);
        await RentAsync(elsewhere, NewBranch(elsewhere));

        var everything = await InRegionAsync(region.Id, VisibleUnits.Everywhere);
        var ofGhent = await InRegionAsync(region.Id, tree => VisibleUnits.Of(tree, [ghent.Id]));
        var ofBruges = await InRegionAsync(region.Id, tree => VisibleUnits.Of(tree, [bruges.Id]));

        Assert.Equal((box, ghent.Id), everything.Items.Select(item => (item.Id, item.BranchId)).Single());
        Assert.Equal(box, ofGhent.Items.Single().Id);
        Assert.Empty(ofBruges.Items);
    }

    private sealed class FixedAccess(
        VisibleUnits visible
    ) : IUnitAccess
    {
        public ValueTask<VisibleUnits> GetAsync(string permission, CancellationToken cancellationToken) =>
            ValueTask.FromResult(visible);
    }
}
