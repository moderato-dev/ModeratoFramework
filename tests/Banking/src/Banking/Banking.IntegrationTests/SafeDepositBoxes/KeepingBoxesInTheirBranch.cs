using Banking.Application.Contracts.Branches;
using Banking.Application.Contracts.SafeDepositBoxes;
using Banking.Application.SafeDepositBoxes;
using Banking.Domain.Customers;
using Banking.Domain.SafeDepositBoxes;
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

    private Task<PagedResult<BoxListItem>> InRegionAsync(UnitId region, Func<UnitTree, VisibleUnits> access) =>
        api.InTenantAsync(BankingApi.Acme, async services =>
        {
            services.GetRequiredService<UnitContextAccessor>().Set(UnitPath.Of<Region>(region));
            var tree = await services.GetRequiredService<IUnitTree>().GetAsync(Cancellation);
            return await new BoxesInRegionHandler(
                    new FixedAccess(access(tree)),
                    services.GetRequiredService<IBoxesInRegionReadStore>())
                .HandleAsync(new PageRequest(), Cancellation);
        });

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

    [Fact]
    public async Task A_list_over_a_region_shows_the_branches_the_user_may_see()
    {
        var (region, ghent, bruges, elsewhere) = (NewId(), NewId(), NewId(), NewId());
        var box = await RentAsync(region, ghent, bruges);
        await RentAsync(elsewhere, NewId());

        var everything = await InRegionAsync(region, VisibleUnits.Everywhere);
        var ofGhent = await InRegionAsync(region, tree => VisibleUnits.Of(tree, [ghent]));
        var ofBruges = await InRegionAsync(region, tree => VisibleUnits.Of(tree, [bruges]));

        Assert.Equal((box, ghent), everything.Items.Select(item => (item.Id, item.BranchId)).Single());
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
