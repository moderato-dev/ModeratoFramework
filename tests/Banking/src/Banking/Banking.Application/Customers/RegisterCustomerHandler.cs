using Banking.Application.Contracts.Customers;
using Banking.Domain.Customers;
using Banking.Domain.Shared.Customers;
using Banking.Domain.Shared.Customers.Errors;
using Moderato.Results;

namespace Banking.Application.Customers;

public sealed class RegisterCustomerHandler(
    ICustomerRepository customers,
    ISanctionsScreening screening
)
{
    public async Task<Result<RegisterCustomerResponse, RegisterCustomerError>> HandleAsync(
        RegisterCustomerRequest request, CancellationToken cancellationToken)
    {
        var name = CustomerName.Create(request.Name);
        if (name.IsFailure)
            return (RegisterCustomerError)name.Error;

        if (await screening.IsListedAsync(name.Value, cancellationToken))
            return (RegisterCustomerError)new CustomerErrors.Sanctioned();

        var customer = Customer.Register(name.Value, request.OnlineBankingUserId);
        var customerId = await customers.AddAsync(customer, cancellationToken);
        return new RegisterCustomerResponse { CustomerId = customerId };
    }
}
