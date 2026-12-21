using System.Net;
using Moderato.Contracts;
using Moderato.Testing.Integration;
using Payments.Application.Contracts.Payments;
using Payments.Domain.Shared.Payments;
using Payments.IntegrationTests.Fixtures;

namespace Payments.IntegrationTests.Payments;

/// <summary>
/// <c>QUERY /api/payments</c>: the back office's paged list, newest first, filtered by state, order and customer.
/// </summary>
[Trait("Category", "slow")]
public sealed class FindPaymentsOverHttp(
    PaymentsApi api
) : IClassFixture<PaymentsApi>
{
    [Fact]
    public async Task The_back_office_finds_payments_newest_first_filtered_by_state_and_customer_in_pages()
    {
        var first = await api.CheckedOutAsync(customerId: "buyer-find-1");
        api.Time.Advance(TimeSpan.FromSeconds(1));
        var second = await api.CheckedOutAsync(customerId: "buyer-find-1");
        api.Time.Advance(TimeSpan.FromSeconds(1));
        var paid = await api.CheckedOutAsync(customerId: "buyer-find-1");
        using var notified = await api.NotifyAsync(api.NotificationFor(paid));
        using var office = api.BackOffice();

        using var pending = await office.QueryAsync(
            "/api/payments",
            new FindPaymentsQuery { CustomerId = "buyer-find-1", State = PaymentState.Pending, PageSize = 1 });
        using var succeeded = await office.QueryAsync(
            "/api/payments",
            new FindPaymentsQuery { CustomerId = "buyer-find-1", State = PaymentState.Succeeded });

        await pending.AssertStatusAsync(HttpStatusCode.OK);
        var page = await pending.ReadAsync<PagedResult<PaymentListItem>>();
        Assert.Equal((2L, 2, second.Id), (page.TotalItems, page.TotalPages, Assert.Single(page.Items).PaymentId));
        Assert.Equal(
            paid.Id,
            Assert.Single((await succeeded.ReadAsync<PagedResult<PaymentListItem>>()).Items).PaymentId);
        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task Without_payments_read_the_list_is_forbidden_and_a_page_size_over_100_is_a_validation_problem()
    {
        using var customer = api.Customer();
        using var office = api.BackOffice();

        using var forbidden = await customer.QueryAsync("/api/payments", new FindPaymentsQuery());
        using var tooBig = await office.QueryAsync("/api/payments", new FindPaymentsQuery { PageSize = 101 });

        Assert.Equal(HttpStatusCode.Forbidden, forbidden.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooBig.StatusCode);
    }
}
