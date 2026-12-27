using System.Net;
using Catalog.Application.Contracts.Performances.Queries;
using Catalog.Application.Contracts.Performances.Requests;
using Catalog.Application.Contracts.Performances.Responses;
using Catalog.Domain.Shared.Performances;
using Catalog.IntegrationTests.Fixtures;
using Moderato.Contracts;
using Moderato.Testing.Integration;

namespace Catalog.IntegrationTests.Performances;

[Trait("Category", "slow")]
public sealed class SchedulePerformanceOverHttp(
    CatalogApi api
) : IClassFixture<CatalogApi>
{
    private const string Route = "/api/catalog/performances";

    private DateTimeOffset NextWeek => api.Time.GetUtcNow().AddDays(7);

    [Fact]
    public async Task A_manager_schedules_a_draft_and_finds_it_at_its_Location()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();

        using var response = await manager.PostWithKeyAsync(Route, new SchedulePerformanceRequest
        {
            HallId = hallId,
            Title = "Swan Lake",
            StartsAt = NextWeek,
            EndsAt = NextWeek.AddHours(2),
        });

        var location = await response.AssertCreatedAsync();
        using var read = await manager.SendAsync(HttpMethod.Get, location.PathAndQuery);
        var performance = await read.ReadAsync<PerformanceResponse>();
        Assert.Equal(
            (hallId, "Swan Lake", PerformanceState.Draft, 1L),
            (performance.HallId, performance.Title, performance.State, performance.Version));
        Assert.Empty(performance.Prices);
    }

    [Fact]
    public async Task Ending_before_it_starts_is_a_validation_problem_on_EndsAt()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();

        using var response = await manager.PostWithKeyAsync(Route, new SchedulePerformanceRequest
        {
            HallId = hallId,
            Title = "Backwards",
            StartsAt = NextWeek,
            EndsAt = NextWeek.AddHours(-1),
        });

        await response.AssertValidationProblemAsync("EndsAt");
    }

    [Fact]
    public async Task A_performance_within_60_minutes_of_another_in_the_hall_is_a_translated_business_rule()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        await manager.ScheduleAsync(hallId, NextWeek);
        manager.DefaultRequestHeaders.AcceptLanguage.ParseAdd("nl");

        using var response = await manager.PostWithKeyAsync(Route, new SchedulePerformanceRequest
        {
            HallId = hallId,
            Title = "Too soon",
            StartsAt = NextWeek.AddHours(2).AddMinutes(30),
            EndsAt = NextWeek.AddHours(4),
        });

        var problem = await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "performances.overlaps");
        Assert.Equal(60, problem.GetParameter<int>("turnaroundMinutes"));
        Assert.Equal(
            "Een andere voorstelling in deze zaal ligt te dichtbij: een zaal heeft 60 minuten nodig tussen twee "
            + "voorstellingen.",
            problem.Detail);
    }

    [Fact]
    public async Task Of_two_overlapping_performances_scheduled_at_once_the_hall_gets_only_the_first()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        api.ConcurrentWrites.BeforeSchedulingIn(hallId);

        using var second = await manager.PostWithKeyAsync(Route, new SchedulePerformanceRequest
        {
            HallId = hallId,
            Title = "Swan Lake",
            StartsAt = NextWeek,
            EndsAt = NextWeek.AddHours(2),
        });

        await second.AssertProblemAsync(HttpStatusCode.Conflict, "concurrency.conflict");
        using var found = await manager.QueryAsync(Route, new FindPerformancesQuery { HallId = hallId });
        Assert.Equal(
            "Scheduled meanwhile",
            Assert.Single((await found.ReadAsync<PagedResult<PerformanceListItem>>()).Items).Title);
    }

    [Fact]
    public async Task The_same_schedule_sent_twice_with_one_idempotency_key_schedules_one_performance()
    {
        using var manager = api.Manager();
        var hallId = await manager.CreateHallAsync();
        var request = new SchedulePerformanceRequest {
            HallId = hallId,
            Title = "Once",
            StartsAt = NextWeek,
            EndsAt = NextWeek.AddHours(2)
        };
        var key = Guid.NewGuid().ToString();

        using var first = await manager.PostWithKeyAsync(Route, request, key);
        using var second = await manager.PostWithKeyAsync(Route, request, key);

        await first.AssertStatusAsync(HttpStatusCode.Created);
        Assert.Equal((HttpStatusCode.Created, first.Headers.Location), (second.StatusCode, second.Headers.Location));
        Assert.Equal("true", Assert.Single(second.Headers.GetValues("Idempotent-Replayed")));
        using var found = await manager.QueryAsync(Route, new FindPerformancesQuery { HallId = hallId });
        Assert.Equal(1, (await found.ReadAsync<PagedResult<PerformanceListItem>>()).TotalItems);
    }

    [Fact]
    public async Task Another_tenants_hall_cannot_be_used()
    {
        using var globex = api.Manager(CatalogApi.Globex);
        var globexHall = await globex.CreateHallAsync();
        using var acme = api.Manager(CatalogApi.Acme);

        using var response = await acme.PostWithKeyAsync(Route, new SchedulePerformanceRequest
        {
            HallId = globexHall,
            Title = "Elsewhere",
            StartsAt = NextWeek,
            EndsAt = NextWeek.AddHours(2),
        });

        await response.AssertProblemAsync(HttpStatusCode.UnprocessableEntity, "halls.unknown");
    }

    [Fact]
    public async Task Without_the_permission_it_is_forbidden_and_without_a_user_unauthorized()
    {
        using var reader = api.Reader();
        using var anonymous = api.CreateAnonymousClient();
        var request = new SchedulePerformanceRequest {
            HallId = default,
            Title = "Nope",
            StartsAt = NextWeek,
            EndsAt = NextWeek.AddHours(2)
        };

        using var forbidden = await reader.PostWithKeyAsync(Route, request);
        using var unauthorized = await anonymous.PostWithKeyAsync(Route, request);

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
}
