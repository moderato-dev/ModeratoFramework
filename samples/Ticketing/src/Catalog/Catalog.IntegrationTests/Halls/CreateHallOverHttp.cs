using System.Net;
using Catalog.Application.Contracts.Halls.Requests;
using Catalog.Application.Contracts.Halls.Responses;
using Catalog.Application.Contracts;
using Catalog.Application.Contracts.Halls;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Contracts;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Halls;

[Trait("Category", "slow")]
public sealed class CreateHallOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private const string Route = "/api/catalog/halls";

    [Fact]
    public async Task A_manager_creates_a_hall_and_finds_it_at_its_Location()
    {
        using var manager = api.Manager();

        using var response = await manager.PostWithKeyAsync(
            Route,
            new CreateHallRequest { Name = "Main hall", Zones = CatalogCalls.SmallHall() });

        var location = await response.AssertCreatedAsync();
        using var read = await manager.SendAsync(HttpMethod.Get, location.PathAndQuery);
        var hall = await read.ReadAsync<HallResponse>();
        Assert.Equal(("Main hall", 8, 1L), (hall.Name, hall.Capacity, hall.Version));
        Assert.Equal(["Stalls", "Balcony"], hall.Zones.Select(zone => zone.Name));
    }

    [Fact]
    public async Task A_hall_without_a_name_is_a_validation_problem_on_the_field()
    {
        using var manager = api.Manager();

        using var response = await manager.PostWithKeyAsync(
            Route,
            new CreateHallRequest { Name = "   ", Zones = CatalogCalls.SmallHall() });

        await response.AssertValidationProblemAsync("Name");
    }

    [Fact]
    public async Task More_than_500_seats_is_a_business_rule_translated_for_the_caller()
    {
        using var manager = api.Manager();
        manager.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl-BE");

        using var response = await manager.PostWithKeyAsync(
            Route,
            new CreateHallRequest { Name = "Arena", Zones = CatalogCalls.HallOf(501) });

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "halls.capacity-exceeded");
        Assert.Equal((501, 500), (problem.GetParameter<int>("actual"), problem.GetParameter<int>("maximum")));
        Assert.Equal("Een zaal heeft hoogstens 500 stoelen; deze indeling heeft er 501.", problem.Detail);
    }

    [Fact]
    public async Task A_seat_label_used_twice_is_a_business_rule_naming_the_seat()
    {
        using var manager = api.Manager();
        var zones = new List<ZoneLayout>
        {
            new() { Name = "Stalls", Rows = [new() { Label = "A", Seats = ["A1", "A2"] }] },
            new() { Name = "Balcony", Rows = [new() { Label = "B", Seats = ["A2"] }] },
        };

        using var response = await manager.PostWithKeyAsync(
            Route,
            new CreateHallRequest { Name = "Twice", Zones = zones });

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "halls.layout-invalid");
        Assert.Equal("Seat A2 appears more than once in the hall.", problem.Detail);
    }

    [Fact]
    public async Task A_zone_name_used_twice_names_the_row_to_correct()
    {
        using var manager = api.Manager();
        var zones = new List<ZoneLayout>
        {
            new() { Name = "Stalls", Rows = [new() { Label = "A", Seats = ["A1"] }] },
            new() { Name = "stalls", Rows = [new() { Label = "B", Seats = ["B1"] }] },
        };

        using var response = await manager.PostWithKeyAsync(
            Route,
            new CreateHallRequest { Name = "Twice", Zones = zones });

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "halls.layout-invalid");
        Assert.Contains(
            "\"field\":\"Zones[1].Name\"",
            problem.Extensions["fieldErrors"]?.ToString(),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task The_same_create_sent_twice_with_one_idempotency_key_creates_one_hall()
    {
        using var manager = api.Manager();
        var name = $"Once {Guid.NewGuid():N}";
        var request = new CreateHallRequest { Name = name, Zones = CatalogCalls.SmallHall() };
        var key = Guid.NewGuid().ToString();

        using var first = await manager.PostWithKeyAsync(Route, request, key);
        using var second = await manager.PostWithKeyAsync(Route, request, key);

        Assert.Equal(
            (await first.ReadAsync<CreateHallResponse>()).HallId,
            (await second.ReadAsync<CreateHallResponse>()).HallId);
        Assert.Equal("true", Assert.Single(second.Headers.GetValues("Idempotent-Replayed")));
        using var list = await manager.SendAsync(HttpMethod.Get, $"{Route}?search={name}");
        Assert.Equal(1, (await list.ReadAsync<PagedResult<HallListItem>>()).TotalItems);
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var reader = api.Reader();
        using var anonymous = api.CreateAnonymousClient();
        var request = new CreateHallRequest { Name = "Nope", Zones = CatalogCalls.SmallHall() };

        using var forbidden = await reader.PostWithKeyAsync(Route, request);
        using var unauthorized = await anonymous.PostWithKeyAsync(Route, request);

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
        Assert.Contains(CatalogPermissions.HallsManage, CatalogPermissions.All);
    }
}
