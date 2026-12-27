using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Messaging.Abstractions;
using Moderato.Testing.Integration;
using Reservations.Application.Contracts.DiscountCodes.Requests;
using Reservations.Application.Contracts.DiscountCodes.Responses;
using Reservations.Application.Orders;
using Reservations.Domain.Shared.DiscountCodes;
using Reservations.IntegrationTests.Fixtures;

namespace Reservations.IntegrationTests.DiscountCodes;

[Trait("Category", "slow")]
public sealed class GetDiscountCodeOverHttp(
    ReservationsApi api
) : IClassFixture<ReservationsApi>
{
    private static string Route(DiscountCodeId discountCodeId) => $"/api/reservations/discount-codes/{discountCodeId}";

    [Fact]
    public async Task The_back_office_reads_a_code_with_its_usage_validity_status_and_the_orders_that_redeemed_it()
    {
        var performanceId = await api.OnSaleAsync();
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("READ"), percentage: 20, maxRedemptions: 5);
        using var customer = api.Customer();
        var placed = await customer.PlaceAsync(performanceId, "S1", "S2");
        using var applied = await customer.ApplyCodeAsync(placed.OrderId, code.Code);
        await customer.CheckedOutAsync(placed.OrderId);
        var total = (await customer.GetOrderAsync(placed.OrderId)).TotalInCents;
        await using (var scope = api.TenantScope())
        {
            var paid = await scope.ServiceProvider.GetRequiredService<MarkOrderPaid>()
                .HandleAsync(
                    new SucceededPayment(placed.OrderId, Guid.CreateVersion7(), total),
                    TestContext.Current.CancellationToken);
            Assert.Equal(MessageOutcomeKind.Handled, paid.Kind);
        }

        await api.RelayAsync(TestContext.Current.CancellationToken);
        await api.RelayAsync(TestContext.Current.CancellationToken);
        using var marketing = api.Marketing();

        using var response = await marketing.SendAsync(HttpMethod.Get, Route(code.DiscountCodeId));

        await response.AssertStatusAsync(HttpStatusCode.OK);
        var read = await response.ReadAsync<DiscountCodeResponse>();
        Assert.Equal(
            (code.Code, 20, 5, 1, 4, DiscountCodeStatus.Active),
            (
                read.Code,
                read.Percentage,
                read.MaxRedemptions,
                read.Redemptions,
                read.RemainingRedemptions,
                read.Status));
        Assert.True(read.ValidFrom < api.Time.GetUtcNow() && api.Time.GetUtcNow() < read.ValidUntil);
        var redeemed = Assert.Single(read.RedeemedBy);
        Assert.Equal((placed.OrderId, total), (redeemed.OrderId, redeemed.TotalInCents));
        Assert.NotNull(redeemed.PaidAt);
    }

    [Fact]
    public async Task The_status_is_a_name_head_answers_too_and_there_is_no_etag_as_the_status_follows_the_clock()
    {
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("NAMED"));
        using var marketing = api.Marketing();

        using var get = await marketing.SendAsync(HttpMethod.Get, Route(code.DiscountCodeId));
        using var head = await marketing.SendAsync(HttpMethod.Head, Route(code.DiscountCodeId));

        using var json = JsonDocument.Parse(await get.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        Assert.Equal("Active", json.RootElement.GetProperty("status").GetString());
        Assert.Equal((HttpStatusCode.OK, false), (head.StatusCode, get.Headers.Contains("ETag")));
    }

    [Fact]
    public async Task A_created_code_answers_with_a_location_to_read_it()
    {
        using var marketing = api.Marketing();
        var now = api.Time.GetUtcNow();
        using var created = await marketing.PostWithKeyAsync("/api/reservations/"
            + "discount-codes", new CreateDiscountCodeRequest
        {
            Code = ReservationsCalls.UniqueCode("HERE"),
            Percentage = 10,
            ValidFrom = now.AddDays(1),
            ValidUntil = now.AddDays(10),
            MaxRedemptions = 3,
        });
        await created.AssertStatusAsync(HttpStatusCode.Created);
        var body = await created.ReadAsync<CreateDiscountCodeResponse>();

        using var read = await marketing.GetAsync(created.Headers.Location, TestContext.Current.CancellationToken);

        Assert.EndsWith(Route(body.DiscountCodeId), created.Headers.Location!.ToString(), StringComparison.Ordinal);
        var code = await read.ReadAsync<DiscountCodeResponse>();
        Assert.Equal(
            (body.DiscountCodeId, DiscountCodeStatus.Scheduled, 0, 3),
            (code.DiscountCodeId, code.Status, code.Redemptions, code.RemainingRedemptions));
        Assert.Empty(code.RedeemedBy);
    }

    [Fact]
    public async Task An_unknown_code_and_another_tenants_code_do_not_exist()
    {
        var globexCode = await api.CreateCodeAsync(
            ReservationsCalls.UniqueCode("GLOBEX"),
            tenant: ReservationsApi.Globex);
        using var marketing = api.Marketing();

        using var unknown = await marketing.SendAsync(HttpMethod.Get, Route(DiscountCodeId.New(api.Time)));
        using var otherTenant = await marketing.SendAsync(HttpMethod.Get, Route(globexCode.DiscountCodeId));

        await unknown.AssertProblemAsync(HttpStatusCode.NotFound, "discount-codes.not-found");
        await otherTenant.AssertProblemAsync(HttpStatusCode.NotFound, "discount-codes.not-found");
    }

    [Fact]
    public async Task Only_the_discount_code_managers_may_read_one()
    {
        var code = await api.CreateCodeAsync(ReservationsCalls.UniqueCode("SECRET"));
        using var customer = api.Customer();
        using var backOffice = api.BackOffice();
        using var anonymous = api.CreateAnonymousClient();

        using var asCustomer = await customer.SendAsync(HttpMethod.Get, Route(code.DiscountCodeId));
        using var asBackOffice = await backOffice.SendAsync(HttpMethod.Get, Route(code.DiscountCodeId));
        using var asAnonymous = await anonymous.SendAsync(HttpMethod.Get, Route(code.DiscountCodeId));

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, HttpStatusCode.Unauthorized),
            (asCustomer.StatusCode, asBackOffice.StatusCode, asAnonymous.StatusCode));
    }
}
