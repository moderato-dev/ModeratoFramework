using System.Net;
using Banking.Application.Contracts.Branches.Responses;
using Banking.Application.Contracts;
using Banking.Domain.Customers;
using Banking.Domain.SafeDepositBoxes;
using Banking.Domain.Shared.Branches;
using Banking.Domain.Shared.Customers;
using Banking.Infrastructure.Database;
using Banking.IntegrationTests.Fixtures;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Context;
using Moderato.Testing.Integration;
using Moderato.Units;
using Moderato.Units.Abstractions;
using Moderato.Units.Primitives;

namespace Banking.IntegrationTests.Branches;

[Trait("Category", "slow")]
public sealed class ManagingBranches(
    BankingApi api
) : IClassFixture<BankingApi>
{
    private static CancellationToken Cancellation => TestContext.Current.CancellationToken;

    private async Task<Region> RegionAsync()
    {
        var region = TestBranches.Region(api.Time);
        var created = await api.InTenantAsync(BankingApi.Acme, services =>
            services.GetRequiredService<IUnitRepository<Region>>().AddAsync(region, Cancellation));
        Assert.True(created.IsSuccess);
        return region;
    }

    private static async Task<UnitId> OpenAsync(HttpClient teller, Region region, string slug)
    {
        using var response = await teller.PostAsync(
            $"/api/banking/regions/{region.Id}/branches",
            new { slug, name = "Ghent" });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<CreateBranchResponse>(BankingJson.Options, Cancellation))!
            .BranchId;
    }

    private static Uri InBranch(Region region, string slug, string path) =>
        new($"/r/{region.Slug}/b/{slug}{path}", UriKind.Relative);

    [Fact]
    public async Task A_new_branch_has_its_own_address()
    {
        using var teller = api.Teller();
        var region = await RegionAsync();
        var customer = await teller.RegisterCustomerAsync("Ada Lovelace");

        await OpenAsync(teller, region, "ghent");

        using var inBranch = await teller.GetAsync(
            InBranch(region, "ghent", $"/api/banking/customers/{customer}"),
            Cancellation);
        using var unknown = await teller.GetAsync(
            InBranch(region, "bruges", $"/api/banking/customers/{customer}"),
            Cancellation);
        Assert.Equal(HttpStatusCode.OK, inBranch.StatusCode);
        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "units.unknown");
    }

    [Fact]
    public async Task Opening_a_branch_is_audited()
    {
        using var teller = api.Teller();
        var region = await RegionAsync();

        var branchId = await OpenAsync(teller, region, "ghent");

        var record = Assert.Single(
            await BankingDatabase.ReadAuditTrailAsync(api.Database, branchId.Value.ToString()));
        Assert.Equal(("branch", "audit.branches.created"), (record.EntityType, record.ScopeKey));
    }

    [Fact]
    public async Task Renaming_archiving_and_restoring_a_branch_are_audited_with_the_changed_fields()
    {
        using var teller = api.Teller();
        var branch = await OpenAsync(teller, await RegionAsync(), "ghent");

        using var renamed = await teller.SendAsync(
            HttpMethod.Put,
            $"/api/banking/branches/{branch}",
            new { slug = "ghent-centre", name = "Ghent Centre" });
        using var archived = await teller.PostAsync($"/api/banking/branches/{branch}/archive", new { });
        using var restored = await teller.PostAsync($"/api/banking/branches/{branch}/restore", new { });

        var records = await BankingDatabase.ReadAuditTrailAsync(api.Database, branch.Value.ToString());
        Assert.Equal(
            [
                "audit.branches.archived: archivedAt",
                "audit.branches.renamed: name, slug",
                "audit.branches.restored: archivedAt",
            ],
            records
                .Where(record => record.Action == "changed")
                .Select(record => $"{record.ScopeKey}: {string.Join(", ", FieldsOf(record).Order())}")
                .Order());

        static IEnumerable<string?> FieldsOf(BankingDatabase.AuditRow record) =>
            record.Changes.EnumerateArray().Select(change => change.GetProperty("field").GetString());
    }

    [Fact]
    public async Task A_slug_is_used_once_in_a_region()
    {
        using var teller = api.Teller();
        var region = await RegionAsync();
        await OpenAsync(teller, region, "ghent");

        using var again = await teller.PostAsync(
            $"/api/banking/regions/{region.Id}/branches",
            new { slug = "ghent", name = "Another" });

        var problem = await again.AssertProblemAsync(HttpStatusCode.Conflict, "units.slug-taken");
        Assert.Contains("\"field\":\"Slug\"", problem.Extensions["fieldErrors"]?.ToString(), StringComparison.Ordinal);
        await OpenAsync(teller, await RegionAsync(), "ghent");
    }

    [Fact]
    public async Task The_old_name_of_a_branch_leads_to_the_new_one()
    {
        using var teller = api.Teller();
        var region = await RegionAsync();
        var branch = await OpenAsync(teller, region, "ghent");
        var customer = await teller.RegisterCustomerAsync("Grace Hopper");

        using var renamed = await teller.SendAsync(
            HttpMethod.Put,
            $"/api/banking/branches/{branch}",
            new { slug = "ghent-centre", name = "Ghent Centre" });
        using var old = await teller.GetAsync(
            InBranch(region, "ghent", $"/api/banking/customers/{customer}"),
            Cancellation);

        Assert.Equal(HttpStatusCode.NoContent, renamed.StatusCode);
        Assert.Equal(HttpStatusCode.TemporaryRedirect, old.StatusCode);
        Assert.Equal(
            InBranch(region, "ghent-centre", $"/api/banking/customers/{customer}"),
            old.Headers.Location);
    }

    [Fact]
    public async Task An_archived_branch_is_read_only_also_for_a_job_until_it_is_restored()
    {
        using var teller = api.Teller();
        var branch = await OpenAsync(teller, await RegionAsync(), "ghent");

        using var archived = await teller.PostAsync($"/api/banking/branches/{branch}/archive", new { });
        var refused = await Record.ExceptionAsync(() => RentInJobAsync(branch));
        using var restored = await teller.PostAsync($"/api/banking/branches/{branch}/restore", new { });

        Assert.Equal(HttpStatusCode.NoContent, archived.StatusCode);
        Assert.Equal(branch, Assert.IsType<UnitArchivedException>(refused).UnitId);
        Assert.Equal(HttpStatusCode.NoContent, restored.StatusCode);
        Assert.Equal(1, await RentInJobAsync(branch));
    }

    [Theory]
    [InlineData("archive")]
    [InlineData("restore")]
    public async Task A_user_without_the_permission_does_not_learn_that_the_branch_exists(string action)
    {
        using var teller = api.Teller();
        var branch = await OpenAsync(teller, await RegionAsync(), "ghent");
        using var clerk = api.Client(BankingApi.Acme, "clerk-1", BankingPermissions.BoxesRead);

        using var response = await clerk.PostAsync($"/api/banking/branches/{branch}/{action}", new { });

        await response.AssertProblemAsync(HttpStatusCode.NotFound, "units.not-found");
    }

    // As the jobs worker does: only the ID of the branch travels, the region is looked up.
    // Returns how many boxes the branch has.
    private async Task<int> RentInJobAsync(UnitId branch)
    {
        var customer = Customer.Register(CustomerName.From("Jane Doe"), onlineBankingUserId: null);
        await api.InTenantAsync(BankingApi.Acme, services =>
        {
            var db = services.GetRequiredService<BankingDbContext>();
            db.Add(customer);
            return db.SaveChangesAsync(Cancellation);
        });
        return await api.InTenantAsync(BankingApi.Acme, async services =>
        {
            var headers = new Dictionary<string, string> { [ContextHeaders.UnitId] = branch.ToString() };
            foreach (var carrier in services.GetServices<IContextCarrier>())
                carrier.Restore(headers, services);

            Assert.Equal(branch, services.GetRequiredService<IUnitContext>().Path!.Units[^1].Value);
            var db = services.GetRequiredService<BankingDbContext>();
            db.Add(SafeDepositBox.Rent(customer.Id, number: 12, api.Time));
            await db.SaveChangesAsync(Cancellation);
            return await db.Set<SafeDepositBox>().CountAsync(Cancellation);
        });
    }
}
