using System.Net;
using Catalog.Application.Contracts.Halls.Queries;
using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Application.Contracts.Halls;
using Catalog.Application.Halls;
using Catalog.Domain.Shared;
using Catalog.IntegrationTests.Fixtures;
using Catalog.Module;
using Moderato.Contracts;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Halls;

[Trait("Category", "slow")]
public sealed class ListHallsOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private const string Route = "/api/catalog/halls";

    [Fact]
    public async Task Halls_are_listed_by_name_in_pages_with_the_totals()
    {
        using var manager = api.Manager();
        var prefix = $"List {Guid.NewGuid():N}";
        foreach (var name in new[] { "Charlie", "Alpha", "Bravo" })
            await manager.CreateHallAsync($"{prefix} {name}");

        using var first = await manager.SendAsync(HttpMethod.Get, $"{Route}?search={prefix}&page=1&pageSize=2");
        using var second = await manager.SendAsync(HttpMethod.Get, $"{Route}?search={prefix}&page=2&pageSize=2");

        var page1 = await first.ReadAsync<PagedResult<HallListItem>>();
        var page2 = await second.ReadAsync<PagedResult<HallListItem>>();
        Assert.Equal([$"{prefix} Alpha", $"{prefix} Bravo"], page1.Items.Select(h => h.Name));
        Assert.Equal([$"{prefix} Charlie"], page2.Items.Select(h => h.Name));
        Assert.Equal((3L, 2, 8), (page1.TotalItems, page1.TotalPages, page2.Items[0].Capacity));
    }

    [Theory]
    [InlineData("", "Alpha")]
    [InlineData("&direction=Descending", "Charlie")]
    [InlineData("&sort=Capacity&direction=Descending", "Bravo")]
    public async Task Halls_are_sorted_on_the_column_and_in_the_direction_asked_for(string sort, string first)
    {
        using var manager = api.Manager();
        var prefix = $"Sort {Guid.NewGuid():N}";
        await manager.CreateHallAsync($"{prefix} Alpha");
        await manager.CreateHallAsync(
            $"{prefix} Bravo",
            [new ZoneLayout { Name = "Floor", Rows = [new RowLayout { Label = "A", Seats = [.. Seats(20)] }] }]);
        await manager.CreateHallAsync($"{prefix} Charlie");

        using var response = await manager.SendAsync(HttpMethod.Get, $"{Route}?search={prefix}{sort}");

        var page = await response.ReadAsync<PagedResult<HallListItem>>();
        Assert.Equal($"{prefix} {first}", page.Items[0].Name);

        static IEnumerable<string> Seats(int count) => Enumerable.Range(1, count).Select(seat => $"A{seat}");
    }

    [Fact]
    public async Task A_page_beyond_the_last_is_an_empty_page_and_a_page_size_above_100_a_validation_problem()
    {
        using var reader = api.Reader();

        using var beyond = await reader.SendAsync(
            HttpMethod.Get,
            $"{Route}?search=nothing-matches-{Guid.NewGuid():N}&page=9");
        using var tooBig = await reader.SendAsync(HttpMethod.Get, $"{Route}?pageSize=101");

        var page = await beyond.ReadAsync<PagedResult<HallListItem>>();
        Assert.Equal((9, 0L), (page.Page, page.TotalItems));
        Assert.Empty(page.Items);
        await tooBig.AssertValidationProblemAsync("PageSize");
    }

    [Fact]
    public async Task Another_tenants_halls_are_not_listed()
    {
        var name = $"Globex only {Guid.NewGuid():N}";
        using var globex = api.Manager(CatalogApi.Globex);
        await globex.CreateHallAsync(name);
        using var acme = api.Reader(CatalogApi.Acme);

        using var response = await acme.SendAsync(HttpMethod.Get, $"{Route}?search={name}");

        Assert.Empty((await response.ReadAsync<PagedResult<HallListItem>>()).Items);
    }

    [Fact]
    public async Task When_the_store_fails_the_caller_gets_a_generic_500_with_a_trace_id_and_no_details()
    {
        await using var failing = await ModuleHostBuilder.For<CatalogModule>()
            .WithConnectionString(CatalogNames.Module, api.Database.ConnectionString)
            .WithTenants(CatalogApi.Acme)
            .ConfigureServices(CatalogApi.AddUnitResolution)
            .ReplaceService<IHallReadStore>(new FailingHallReadStore())
            .StartAsync(TestContext.Current.CancellationToken);
        using var reader = failing.CreateClientAs(
            user => user.WithId("reader").InTenant(CatalogApi.Acme).WithPermissions("catalog.read"));

        using var response = await reader.SendAsync(HttpMethod.Get, Route);

        var problem = await response.AssertProblemAsync(HttpStatusCode.InternalServerError);
        Assert.NotNull(problem.GetTraceId());
        var body = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        Assert.DoesNotContain(FailingHallReadStore.Secret, body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var other = api.Client(CatalogApi.Acme, "user-2", "some.other.permission");
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await other.SendAsync(HttpMethod.Get, Route);
        using var unauthorized = await anonymous.SendAsync(HttpMethod.Get, Route);

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }

    private sealed class FailingHallReadStore : IHallReadStore
    {
        public const string Secret = "connection to sql-prod-7 refused";

        public Task<PagedResult<HallListItem>> ListAsync(ListHallsQuery query, CancellationToken cancellationToken) =>
            throw new InvalidOperationException(Secret);
    }
}
