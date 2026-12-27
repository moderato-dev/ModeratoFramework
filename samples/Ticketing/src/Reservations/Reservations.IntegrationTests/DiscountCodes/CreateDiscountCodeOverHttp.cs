using System.Net;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.DiscountCodes.Requests;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.DiscountCodes;

[Trait("Category", "slow")]
public sealed class CreateDiscountCodeOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private const string Route = "/api/reservations/discount-codes";

    private CreateDiscountCodeRequest Request(string code, int percentage = 20) => new()
    {
        Code = code,
        Percentage = percentage,
        ValidFrom = api.Time.GetUtcNow(),
        ValidUntil = api.Time.GetUtcNow().AddDays(30),
        MaxRedemptions = 50,
    };

    [Fact]
    public async Task A_new_code_is_stored_upper_case_and_audited()
    {
        using var marketing = api.Marketing();
        var entered = $"winter-{Guid.NewGuid():N}"[..16];
        var code = entered.ToUpperInvariant();

        using var response = await marketing.PostWithKeyAsync(Route, Request(entered));

        await response.AssertStatusAsync(HttpStatusCode.Created);
        var created = await response.ReadAsync<CreateDiscountCodeResponse>();
        Assert.Equal(code, created.Code);
        Assert.Contains(
            await ReservationsTables.ReadOutboxAsync(
                api.Database.ConnectionString,
                $"discount-code:{created.DiscountCodeId.Value}"),
            row => row.Type == "reservations.audit-recorded.v1" && row.BodyJson.GetProperty(
                "scopeKey").GetString() == "audit.discount-codes.created");
    }

    [Fact]
    public async Task A_code_taken_in_the_tenant_is_a_conflict_but_another_tenant_may_use_it()
    {
        using var acme = api.Marketing();
        using var globex = api.Marketing(ReservationsApi.Globex);
        var code = ReservationsCalls.UniqueCode("TAKEN");
        using var first = await acme.PostWithKeyAsync(Route, Request(code));

        using var again = await acme.PostWithKeyAsync(Route, Request(code));
        using var elsewhere = await globex.PostWithKeyAsync(Route, Request(code));

        Assert.Equal(
            code,
            (await again.AssertProblemAsync(
                HttpStatusCode.Conflict,
                "discount-codes.not-available")).GetParameter<string>("enteredCode"));
        await elsewhere.AssertStatusAsync(HttpStatusCode.Created);
    }

    [Fact]
    public async Task Of_two_creates_of_one_code_at_once_the_second_gets_the_same_conflict()
    {
        using var marketing = api.Marketing();
        var code = ReservationsCalls.UniqueCode("RACE");
        api.ConcurrentCodes.Before(code);

        using var second = await marketing.PostWithKeyAsync(Route, Request(code));

        var problem = await second.AssertProblemAsync(HttpStatusCode.Conflict, "discount-codes.not-available");
        Assert.Equal(code, problem.GetParameter<string>("enteredCode"));
    }

    [Fact]
    public async Task A_malformed_code_and_a_validity_that_ends_before_it_starts_are_invalid_per_field()
    {
        using var marketing = api.Marketing();

        using var malformed = await marketing.PostWithKeyAsync(Route, Request("A B"));
        using var backwards = await marketing.PostWithKeyAsync(
            Route,
            Request(ReservationsCalls.UniqueCode("BACK")) with { ValidUntil = api.Time.GetUtcNow().AddDays(-1) });
        using var tooMuch = await marketing.PostWithKeyAsync(
            Route,
            Request(ReservationsCalls.UniqueCode("MUCH"), percentage: 101));

        await malformed.AssertValidationProblemAsync("Code");
        await backwards.AssertValidationProblemAsync("ValidUntil");
        await tooMuch.AssertValidationProblemAsync("Percentage");
    }

    [Fact]
    public async Task The_same_idempotency_key_twice_creates_one_code()
    {
        using var marketing = api.Marketing();
        var key = Guid.NewGuid().ToString();
        var request = Request(ReservationsCalls.UniqueCode("ONCE"));

        using var first = await marketing.PostWithKeyAsync(Route, request, key);
        using var second = await marketing.PostWithKeyAsync(Route, request, key);

        Assert.Equal(
            (await first.ReadAsync<CreateDiscountCodeResponse>()).DiscountCodeId,
            (await second.ReadAsync<CreateDiscountCodeResponse>()).DiscountCodeId);
    }

    [Fact]
    public async Task Customers_are_forbidden_and_without_a_user_it_is_unauthorized()
    {
        using var customer = api.Customer();
        using var anonymous = api.CreateAnonymousClient();

        using var forbidden = await customer.PostWithKeyAsync(Route, Request(ReservationsCalls.UniqueCode("NOPE")));
        using var unauthorized = await anonymous.PostWithKeyAsync(Route, Request(ReservationsCalls.UniqueCode("NOPE")));

        Assert.Equal(
            (HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (forbidden.StatusCode, unauthorized.StatusCode));
    }
}
