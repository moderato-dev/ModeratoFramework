using Moderato.Results.Tests.Fixtures;
using Xunit;

namespace Moderato.Results.Tests;

/// <summary>The handler and endpoint shapes from the skills compile and route every error.</summary>
public sealed class OpeningAnAccountEndToEnd
{
    private const long CustomerId = 1;

    [Fact]
    public async Task A_valid_request_is_created() =>
        Assert.StartsWith(
            "201 ",
            await RunAsync(new CustomerAccounts(CustomerId, false, 0), "Savings"),
            StringComparison.Ordinal);

    [Fact]
    public async Task An_invalid_name_is_a_validation_error() =>
        Assert.Equal("400 accounts.name-invalid", await RunAsync(new CustomerAccounts(CustomerId, false, 0), " "));

    [Fact]
    public async Task An_unknown_customer_is_not_found() =>
        Assert.Equal("404 customers.not-found", await RunAsync(customer: null, "Savings"));

    [Fact]
    public async Task A_customer_at_the_limit_breaks_a_business_rule_with_parameters() =>
        Assert.Equal(
            "422 accounts.max-reached 6/5",
            await RunAsync(new CustomerAccounts(CustomerId, false, 5), "Savings"));

    [Fact]
    public async Task A_blocked_customer_breaks_a_business_rule() =>
        Assert.Equal(
            "422 accounts.customer-blocked",
            await RunAsync(new CustomerAccounts(CustomerId, true, 0), "Savings"));

    [Fact]
    public async Task A_concurrent_save_is_a_conflict() =>
        Assert.Equal("409 concurrency.conflict",
            await RunAsync(new CustomerAccounts(CustomerId, false, 0), "Savings", hasConflict: true));

    private static async Task<string> RunAsync(CustomerAccounts? customer, string name, bool hasConflict = false)
    {
        var handler = new OpenAccountHandler(new CustomerAccountsRepository(customer, hasConflict));

        var result = await handler.HandleAsync(CustomerId, name, TestContext.Current.CancellationToken);

        return OpenAccountEndpoint.ToResponse(result);
    }
}
