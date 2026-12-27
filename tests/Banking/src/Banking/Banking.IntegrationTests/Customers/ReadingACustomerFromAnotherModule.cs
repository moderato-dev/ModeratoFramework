using Banking.Application.Contracts.Customers.Queries;
using Banking.Application.Contracts.Customers.Responses;
using Banking.Domain.Shared.Customers.Errors;
using Banking.IntegrationTests.Fixtures;
using Microsoft.Extensions.DependencyInjection;
using Moderato.Contracts;
using Moderato.Results;
using Moderato.Testing;

namespace Banking.IntegrationTests.Customers;

[Trait("Category", "slow")]
public sealed class ReadingACustomerFromAnotherModule(
    BankingApi api
) : IClassFixture<BankingApi>
{
    [Fact]
    public async Task The_query_answers_through_its_interface_in_the_tenant_of_the_caller_only()
    {
        using var teller = api.Teller();
        var customerId = await teller.RegisterCustomerAsync("Grace Hopper");

        var mine = await AskAsync(BankingApi.Acme);
        var elsewhere = await AskAsync(BankingApi.Globex);

        Assert.Equal("Grace Hopper", mine.AssertSuccess().Name);
        elsewhere.AssertFailure().Is<CustomerErrors.NotFound>();

        Task<Result<CustomerResponse, CustomerErrors.NotFound>> AskAsync(string tenant) =>
            api.InTenantAsync(tenant, services => services
                .GetRequiredService<
                    IQueryHandler<GetCustomerQuery, Result<CustomerResponse, CustomerErrors.NotFound>>>()
                .HandleAsync(new GetCustomerQuery(customerId), TestContext.Current.CancellationToken));
    }
}
